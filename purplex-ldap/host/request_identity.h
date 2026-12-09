#pragma once
#include "host_runtime.h"
#include <array>
#include <vector>

namespace purplex_ldap {

class RequestIdentity {
  public:
    RequestIdentity(FunctionBindings& functions, void* thread_state) : functions_(functions), thread_state_(thread_state) {}
    std::string sid_text();
    PurplexRulesIdentity supplier() { return {&supply, this}; }
  private:
    static std::int32_t supply(void* context, PurplexRulesSidSet* result) noexcept;
    bool load();
    bool load_user();
    bool load_groups();
    FunctionBindings& functions_;
    void* thread_state_;
    bool loaded_ = false;
    bool known_ = false;
    std::vector<std::byte> token_data_;
    std::vector<PurplexRulesSid> groups_;
    std::array<std::uint8_t, SECURITY_MAX_SID_SIZE> user_sid_{};
    PurplexRulesSidSet sids_{};
};
} // namespace purplex_ldap
