// 후킹을 확정한 뒤 규칙 받기 스레드가 한 주기마다 하는 일입니다(RPC-003 BR-17, BR-72, BR-77, BR-78).
#pragma once

#include <cstdint>

#include "counter_change.h"
#include "protection_state.h"
#include "rule_intake.h"
#include "shared_rule_header.h"

namespace purplex_rpc {

struct WorkerStep {
    std::int64_t next_wait_ms;
    // 후킹 뒤에는 DLL을 내리지 않으므로 언제나 false입니다(BR-69). 호스트가 같은 모양을 쓰려고 둡니다.
    bool stop_requested;
    // 이번 주기에 관리 줄을 새로 넣었으면 호스트가 전송 스레드를 깨웁니다. 남은 줄만으로 깨우면 재시도 간격이 깨집니다(BR-78).
    bool wake_sender;
};

class ProtectionWorker {
  public:
    // intake는 시작 판단이 첫 문서를 적용한 객체입니다. 같은 문서를 다시 보고하지 않고 칸 정보를 이어 씁니다(BR-77).
    ProtectionWorker(ProtectionState& state, RuleIntake& intake, std::int64_t protection_added_ms) :
        state_(state),
        intake_(intake),
        counters_(protection_added_ms) {}

    WorkerStep step(std::int64_t now_ms, const purplex_hostkit::MemoryWindow& window);

  private:
    void report_counters(std::int64_t now_ms);

    ProtectionState& state_;
    RuleIntake& intake_;
    CounterChangeSchedule counters_;
};

} // namespace purplex_rpc
