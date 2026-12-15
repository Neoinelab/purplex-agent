#pragma once
#include "checked_request_memory.h"
#include "decision_event.h"
#include "enforcement.h"
#include "hook_barrier.h"
#include "host_runtime.h"
#include "request_flow.h"
#include "request_identity.h"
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

class RequestWork {
  public:
    RequestWork(HostRuntime& state, HookRequest input) :
        state_(state), input_(input), identity_(state.functions, input.thread_state), policy_(state.policy.get()) {}
    template <class Call> int run(Call& call) {
        LocalRequestMemory local;
        CheckedRequestMemory memory(local);
        // 생성자에서 잡은 정책의 상한과 해시를 넘긴다. 빠뜨리면 기본 상한으로 읽으므로 꼭 넘긴다(LDAP-008 BR-21).
        const RequestSource source{memory, {input_.operation, reinterpret_cast<std::uintptr_t>(input_.message)}, applied_policy(*policy_)};
        return process_request(call, source, RequestHandlers{
            [this](DecodedRequest& request) { return judge(request); },
            [this] { mask_search(); },
            [this](RequestEvent& event) { record(event); }});
    }
  private:
    // 판정하는 요청만 기록 없는 연결로 센다(LDAP-007 BR-16). 상한 초과 요청은 판정하지 않으므로 세지 않는다.
    enum class OriginUse {
        kJudged,
        kLimitExceeded
    };
    void fill_origin(RequestEvent& event, OriginUse use) {
        const auto key = reinterpret_cast<std::uintptr_t>(input_.connection);
        connection_ = use == OriginUse::kJudged ? state_.connections.find_for_request(key)
                                                : state_.connections.find(key);
        event.source_ip = connection_.address;
        event.source_port = connection_.port;
        event.user = connection_.user.empty() ? state_.names.name_or_sid(identity_.sid_text()) : connection_.user;
    }
    RequestVerdict judge(DecodedRequest& request) {
        auto& event = request.event;
        fill_origin(event, OriginUse::kJudged);
        attributes_.reserve(event.attributes.size());
        for (const auto& name : event.attributes) { attributes_.push_back(text_reference(name)); }
        const PurplexRulesLdapRequest rules_request{input_.operation, request.scope, text_reference(event.source_ip), text_reference(event.user),
            text_reference(event.dn), text_reference(event.filter), text_reference(event.oid), attributes_.data(), attributes_.size(), identity_.supplier()};
        if (purplex_rules_evaluate_ldap(policy_->policy.get(), &rules_request, &decision_) != 0) { throw std::runtime_error("LDAP 판정 오류"); }
        oversized_ = request.oversized_attributes;
        const EnforcementDecision enforcement{decision_.action == PURPLEX_RULES_ACTION_BLOCK,
            input_.operation == PURPLEX_RULES_LDAP_SEARCH, decision_.audit != 0 || debug()};
        // 판정이 끝났으므로 이벤트를 복사하지 않고 옮긴다. 규칙 함수에 넘긴 글자 참조는 더 쓰지 않는다.
        return RequestVerdict{enforcement, std::move(event)};
    }
    bool debug() const { return state_.debug_logging.load(std::memory_order_relaxed); }
    void record(RequestEvent& event) {
        if (!event.input_limit.empty()) {
            // 상한 초과 이벤트는 audit 값과 상관없이 보낸다(LDAP-004 BR-3). RulesetHash 는 core 가 읽기에 쓴 정책으로 채웠다.
            fill_origin(event, OriginUse::kLimitExceeded);
            state_.audit(event);
            if (debug()) { state_.diagnostic(*policy_, event); }
            return;
        }
        if (oversized_) { state_.count_lost(); return; }
        fill_event_from_decision(event, *policy_, decision_);
        if (decision_.audit != 0) { state_.audit(event); }
        if (debug()) { state_.diagnostic(*policy_, event); }
    }
    void mask_search() {
        const EmptySearchSelection empty;
        checked_request_access([&] { std::memcpy(static_cast<std::byte*>(input_.message) + 48, &empty, sizeof empty); });
    }
    HostRuntime& state_;
    HookRequest input_;
    RequestIdentity identity_;
    const PolicyDocument* policy_;
    PurplexRulesDecision decision_{};
    bool oversized_ = false;
    ConnectionFacts connection_;
    std::vector<PurplexRulesText> attributes_;
};

template <class Call> int dispatch_request(Call& call, HostRuntime& state, HookRequest input) {
    if (!state.ready.load(std::memory_order_acquire) || state.policy.get() == nullptr) { return call.call_original(); }
    auto work = std::make_unique<RequestWork>(state, input);
    return with_request_cleanup(work, [&](auto& context) { return context.run(call); });
}

} // namespace purplex_ldap
