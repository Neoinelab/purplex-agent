// 공유 메모리의 정규화된 RpcRuleSet 문서를 컴파일한 불변 정책입니다(RPC-003 BR-18·BR-19).
// 컴파일은 규칙 받기 스레드에서만, 판정과 이름 조회는 요청 스레드에서도 합니다(BR-22).
#pragma once

#include <cstddef>
#include <cstdint>
#include <memory>
#include <span>
#include <string>
#include <string_view>

#include "purplex_rules.h"

namespace purplex_rpc {

class RpcPolicy {
    // compile만 만들 수 있게 하는 표시입니다. 원시 new 없이 make_unique를 쓰려고 생성자는 공개합니다.
    struct Key {
        explicit Key() = default;
    };
    struct PolicyRelease {
        void operator()(PurplexRulesPolicy* policy) const {
            purplex_rules_policy_free(policy);
        }
    };

  public:
    // 실패하면 nullptr이고 first_error에 규칙 DLL이 돌려준 첫 오류 문구를 담는다(없으면 빈 글자).
    static std::unique_ptr<RpcPolicy>
    compile(std::span<const std::uint8_t> document, std::string& first_error);

    // 지금 운영에서 받지 않는 규칙이 있으면 첫 오류 문구, 없으면 빈 글자다(PRD FR-RULE-07·08).
    static std::string enforcement_error(std::span<const std::uint8_t> document);

    RpcPolicy(Key, PurplexRulesPolicy* handle);
    RpcPolicy(const RpcPolicy&) = delete;
    RpcPolicy& operator=(const RpcPolicy&) = delete;
    ~RpcPolicy();

    const PurplexRulesPolicy* handle() const {
        return handle_.get();
    }
    // 정규화 문서 바이트의 해시다. 칸 정보의 문서 해시와 같은 값이다(RPC-001 BR-9).
    std::uint64_t hash() const {
        return hash_;
    }
    std::size_t rule_count() const {
        return rule_count_;
    }
    // 대표 규칙 번호의 이름이다. 번호가 없거나(-1) 범위 밖이면 빈 글자다.
    std::string_view rule_name(std::int32_t index) const;
    bool rule_verbose(std::int32_t index) const;

  private:
    std::unique_ptr<PurplexRulesPolicy, PolicyRelease> handle_;
    std::uint64_t hash_;
    std::size_t rule_count_;
};

} // namespace purplex_rpc
