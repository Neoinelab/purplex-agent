#include "protection_session.h"

#include <stdexcept>
#include <string>

#include "background_work.h"
#include "call_decode.h"
#include "event_pipe.h"
#include "fault_barrier.h"
#include "protection_worker.h"
#include "trust_judgement.h"

namespace purplex_rpc {

namespace {

// 파이프 권한 값은 RPC-001 BR-8입니다. GENERIC_WRITE는 인스턴스 만들기 권한까지 요청하므로 쓰지 않습니다(BR-51).
constexpr DWORD kPipeAccess = 0x00120082;
constexpr DWORD kDiagnosticIdleMs = 200;
// RPC DLL은 수십 개 프로세스에 들어가므로 빈 큐를 드물게 봅니다. 관리 줄은 작업 스레드가 깨웁니다(BR-78).
constexpr DWORD kSenderIdleWaitMs = 200;
constexpr DWORD kWaitFailurePauseMs = 1000;
constexpr std::int64_t kLongestWaitMs = 0x7FFFFFFF;
constexpr DWORD kImagePathUnits = 32768;

ProcessIdentity current_process() {
    std::wstring path(kImagePathUnits, L'\0');
    const DWORD length = GetModuleFileNameW(nullptr, path.data(), kImagePathUnits);
    path.resize(length < kImagePathUnits ? length : 0);
    const std::u16string_view units(reinterpret_cast<const char16_t*>(path.data()), path.size());
    return ProcessIdentity{GetCurrentProcessId(), utf8_from_units(units)};
}

void output_debug_line(const std::string& line) {
    const int length = static_cast<int>(line.size());
    const int units = MultiByteToWideChar(CP_UTF8, 0, line.data(), length, nullptr, 0);
    std::wstring text(static_cast<std::size_t>(units), L'\0');
    MultiByteToWideChar(CP_UTF8, 0, line.data(), length, text.data(), units);
    text += L'\n';
    OutputDebugStringW(text.c_str());
}

DWORD wait_of(std::int64_t milliseconds) {
    return static_cast<DWORD>(milliseconds < 0 ? 0 : (milliseconds > kLongestWaitMs ? kLongestWaitMs : milliseconds));
}

// 남은 후킹이 DLL 코드를 계속 가리키므로 누가 FreeLibrary를 불러도 내려가지 않게 합니다(BR-13).
void pin_module_at(const void* address) {
    HMODULE pinned = nullptr;
    GetModuleHandleExW(
            GET_MODULE_HANDLE_EX_FLAG_PIN | GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS,
            static_cast<LPCWSTR>(address),
            &pinned
    );
}

} // namespace

ProtectionSession::ProtectionSession(HMODULE module) : module_(module), state_(current_process(), clock_) {}

ProtectionSession::~ProtectionSession() {
    stop_background();
}

bool ProtectionSession::run() {
    start_background();
    StartupActions actions(module_, state_, resources_);
    // 첫 문서를 적용한 규칙 받기 판단을 후킹 뒤 작업 주기가 그대로 이어 씁니다(BR-77).
    RuleIntake intake(state_);
    const StartupVerdict verdict = DllStartup(actions, state_, intake).run();
    // 시작 단계가 넣은 시작 보고(protection_added, config_updated) 또는 해제 보고를 빈 큐 대기 없이 보냅니다(BR-78).
    SetEvent(wake_.get());
    if (verdict == StartupVerdict::hooked) {
        pin_modules();
        watch_rules(intake);
    }
    // 아직 후킹이 없으므로 다른 스레드가 DLL 코드 안에 있을 수 없습니다. 관리 이벤트만 최대 5초 보냅니다(BR-10).
    purplex_hostkit::wait_management_drained(state_.events, purplex_hostkit::kManagementDrainLimitMs);
    stop_background();
    return verdict == StartupVerdict::not_hooked_unload;
}

void ProtectionSession::start_background() {
    wake_.reset(CreateEventW(nullptr, FALSE, FALSE, nullptr));
    if (!wake_) {
        throw std::runtime_error("이벤트 전송 깨우기를 준비하지 못했습니다");
    }
    sender_ = std::jthread([this] {
        send_events();
    });
    diagnostics_ = std::jthread([this] {
        write_diagnostics();
    });
}

void ProtectionSession::stop_background() {
    if (!sender_.joinable() && !diagnostics_.joinable()) {
        return;
    }
    purplex_hostkit::stop_background(stopping_, wake_.get(), {&sender_, &diagnostics_});
}

void ProtectionSession::pin_modules() {
    pin_module_at(module_);
    pin_module_at(resources_.rules.get());
}

void ProtectionSession::watch_rules(RuleIntake& intake) {
    ProtectionWorker worker(state_, intake, purplex_hostkit::tick_now());
    const purplex_hostkit::MemoryWindow window = resources_.channel->window();
    const HANDLE changed = resources_.channel->changed.get();
    // 후킹 뒤에는 어떤 오류에도 보호를 멈추지 않고 다음 주기에 다시 확인합니다(BR-69, BR-70).
    for (;;) {
        const WorkerStep step = purplex_hostkit::fault_barrier(
                state_.counters.faults(),
                [] {
                    return WorkerStep{1000, false, false};
                },
                [&](purplex_hostkit::BarrierCall<WorkerStep>&) {
                    return worker.step(purplex_hostkit::tick_now(), window);
                }
        );
        // 요청 경로는 깨우지 않습니다(BR-48). 일반 이벤트는 빈 큐 대기만큼 늦을 수 있습니다.
        if (step.wake_sender) {
            SetEvent(wake_.get());
        }
        if (WaitForSingleObject(changed, wait_of(step.next_wait_ms)) == WAIT_FAILED) {
            Sleep(kWaitFailurePauseMs);
        }
    }
}

void ProtectionSession::send_events() {
    const purplex_hostkit::EventPipe pipe{
            L"\\\\.\\pipe\\PurplexRpcEvents", kPipeAccess, purplex_hostkit::rpc_pipe_server_profile(), kSenderIdleWaitMs
    };
    const purplex_hostkit::PipeFeed feed{state_.events, stopping_, wake_.get(), state_.counters.other_lost_cell()};
    while (!stopping_.load(std::memory_order_acquire)) {
        purplex_hostkit::fault_barrier(
                state_.counters.faults(),
                [] {
                    return 0;
                },
                [&](purplex_hostkit::BarrierCall<int>&) {
                    purplex_hostkit::transmit_events(pipe, feed);
                    return 0;
                }
        );
    }
}

// 진단은 디버그 출력으로만 내보냅니다. 여러 프로세스가 한 파일을 쓰면 권한 문제가 생기기 때문입니다(BR-56).
void ProtectionSession::write_diagnostics() {
    while (!stopping_.load(std::memory_order_acquire)) {
        purplex_hostkit::fault_barrier(
                state_.counters.faults(),
                [] {
                    return 0;
                },
                [&](purplex_hostkit::BarrierCall<int>&) {
                    const std::string* line = state_.diagnostics.front();
                    if (line == nullptr) {
                        Sleep(kDiagnosticIdleMs);
                        return 0;
                    }
                    output_debug_line(*line);
                    state_.diagnostics.pop_front();
                    return 0;
                }
        );
    }
}

} // namespace purplex_rpc
