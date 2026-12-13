// RPC DLL 작업 스레드 하나의 일입니다. 시작 판단, 배경 스레드(전송, 진단 출력), 후킹 뒤 규칙 확인 반복을 묶습니다
// (RPC-003 BR-9, BR-10, BR-13, BR-56, BR-69, BR-70).
#pragma once

#include <atomic>
#include <thread>

#include "host_clock.h"
#include "protection_state.h"
#include "rule_intake.h"
#include "startup_actions.h"

namespace purplex_rpc {

class ProtectionSession {
  public:
    explicit ProtectionSession(HMODULE module);
    ProtectionSession(const ProtectionSession&) = delete;
    ProtectionSession& operator=(const ProtectionSession&) = delete;
    ~ProtectionSession();

    // 후킹을 확정하면 돌아오지 않습니다. 후킹하지 않았으면 DLL을 내려도 될 때 true, 남겨야 할 때 false입니다.
    bool run();

  private:
    void start_background();
    void stop_background();
    void pin_modules();
    [[noreturn]] void watch_rules(RuleIntake& intake);
    void send_events();
    void write_diagnostics();

    HMODULE module_;
    purplex_hostkit::SystemUnixClock clock_;
    ProtectionState state_;
    SessionResources resources_;
    std::atomic<bool> stopping_{false};
    purplex_hostkit::KernelResource wake_;
    std::jthread sender_;
    std::jthread diagnostics_;
};

} // namespace purplex_rpc
