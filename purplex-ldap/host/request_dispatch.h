#pragma once
#include "host_runtime.h"
#include "hook_barrier.h"
#include "request_decode.h"
#include "request_identity.h"
#include "enforcement.h"
#include "checked_request_memory.h"
#include "request_lifetime.h"
#include <cstring>
#include <vector>

namespace purplex_ldap {

class LocalRequestMemory : public RequestMemory {
  public:
    void read(std::uintptr_t address, std::span<std::byte> destination) const override {
        if (!destination.empty()) { std::memcpy(destination.data(), reinterpret_cast<const void*>(address), destination.size()); }
    }
};

struct HookRequest { int operation; void* connection; void* thread_state; void* message; };
inline PurplexRulesText text_reference(std::string_view text) { return {text.data(), text.size()}; }

void finish_audit(RequestEvent& event, const PolicyDocument& policy, const PurplexRulesDecision& decision);

class RequestWork {
  public:
    RequestWork(HostRuntime& state, HookRequest input) : state_(state), input_(input), identity_(state.functions, input.thread_state) {}
    template <class Call> int run(Call& call) {
        const auto* policy = state_.policy.get();
        LocalRequestMemory local;
        CheckedRequestMemory memory(local);
        decoded_ = decode_request(memory, {input_.operation, reinterpret_cast<std::uintptr_t>(input_.message)});
        auto& event = decoded_.event;
        connection_ = state_.connections.find(reinterpret_cast<std::uintptr_t>(input_.connection));
        event.source_ip = connection_.address;
        event.source_port = connection_.port;
        event.user = connection_.user.empty() ? state_.names.name_or_sid(identity_.sid_text()) : connection_.user;
        attributes_.reserve(event.attributes.size());
        for (const auto& name : event.attributes) { attributes_.push_back(text_reference(name)); }
        const PurplexRulesLdapRequest request{input_.operation, decoded_.scope, text_reference(event.source_ip), text_reference(event.user),
            text_reference(event.dn), text_reference(event.filter), text_reference(event.oid), attributes_.data(), attributes_.size(), identity_.supplier()};
        PurplexRulesDecision decision{};
        if (purplex_rules_evaluate_ldap(policy->policy.get(), &request, &decision) != 0) { throw std::runtime_error("LDAP 판정 오류"); }
        const EnforcementDecision enforcement{decision.action == PURPLEX_RULES_ACTION_BLOCK,
            input_.operation == PURPLEX_RULES_LDAP_SEARCH, decision.audit != 0 || policy->debug};
        return enforce_request(call, enforcement, RequestActions{
            [&] { mask_search(); }, [&] {
                if (decoded_.oversized_attributes) { state_.count_lost(); return; }
                finish_audit(event, *policy, decision);
                if (decision.audit != 0) { state_.audit(event); }
                if (policy->debug) { state_.diagnostic(*policy, event); }
            }});
    }
  private:
    void mask_search() {
        const EmptySearchSelection empty;
        checked_request_access([&] { std::memcpy(static_cast<std::byte*>(input_.message) + 48, &empty, sizeof empty); });
    }
    HostRuntime& state_;
    HookRequest input_;
    RequestIdentity identity_;
    DecodedRequest decoded_;
    ConnectionFacts connection_;
    std::vector<PurplexRulesText> attributes_;
};

template <class Call> int dispatch_request(Call& call, HostRuntime& state, HookRequest input) {
    if (!state.ready.load(std::memory_order_acquire) || state.policy.get() == nullptr) { return call.call_original(); }
    auto work = std::make_unique<RequestWork>(state, input);
    return with_request_cleanup(work, [&](auto& context) { return context.run(call); });
}

} // namespace purplex_ldap
