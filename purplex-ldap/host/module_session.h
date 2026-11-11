#pragma once
#include "rule_receiver.h"
#include <thread>

namespace purplex_ldap {

// 지연 로드 도우미는 이 이름을 import 표의 이름과 대소문자까지 똑같이 비교한다.
inline constexpr char kRulesDllName[] = "purplex-rules.dll";

class ModuleSession {
  public:
    explicit ModuleSession(HMODULE module);
    ~ModuleSession();
    void run();
    void finish() noexcept;
    // 후킹을 풀지 못해 DLL과 후킹이 쓰는 상태를 남겨야 하면 true다(LDAP-004 BR-24).
    bool hooks_left_behind() const { return hooks_left_behind_; }
    HostRuntime& state() { return state_; }
  private:
    void watch_rules();
    bool change_hooks(bool attach) noexcept;
    bool release_hooks() noexcept;
    void leave_hooks_behind() noexcept;
    void announce_removal(std::string_view reason) noexcept;
    void drain_management() noexcept;
    void stop_workers() noexcept;
    HMODULE module_;
    LoadedModule rules_;
    HostRuntime state_;
    RuleReceiver receiver_;
    std::jthread sender_;
    std::jthread resolver_;
    std::jthread diagnostic_writer_;
    bool attached_ = false;
    bool finished_ = false;
    bool hooks_left_behind_ = false;
    std::vector<KernelResource> pending_threads_;
};

} // namespace purplex_ldap
