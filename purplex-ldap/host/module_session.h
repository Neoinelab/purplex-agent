#pragma once
#include "rule_receiver.h"
#include <thread>

namespace purplex_ldap {

class ModuleSession {
  public:
    explicit ModuleSession(HMODULE module);
    ~ModuleSession();
    void run();
    void finish() noexcept;
    HostRuntime& state() { return state_; }
  private:
    HMODULE module_;
    LoadedModule rules_;
    HostRuntime state_;
    RuleReceiver receiver_;
    std::jthread sender_;
    std::jthread resolver_;
    std::jthread diagnostic_writer_;
    bool attached_ = false;
    bool finished_ = false;
    std::vector<KernelResource> pending_threads_;
};

} // namespace purplex_ldap
