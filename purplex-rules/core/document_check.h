// 규칙 문서의 검증과 정규화(RULE-001 3.1): 다섯 단계를 순서대로, 여섯째는
// 정규화용이며 호출자가 결과에서 읽을 수 있는 모든 것을 담는다. OS 호출 없는 순수 함수다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <optional>
#include <span>
#include <string>
#include <vector>

#include "canonical_writer.h"
#include "document_policy.h"

namespace purplex_rules {

struct DocumentReport {
    bool accepted = false;
    std::vector<std::string> errors;
    std::vector<std::string> warnings;
    std::int32_t kind = 0; // 요약(BR-50): 거부되면 0 값이다.
    std::optional<std::string> version;
    std::optional<std::string> updated_at; // 정규화 결과는 기본 시각으로 채운 값도 담는다(LDAP-001 BR-99).
    std::size_t rule_count = 0;
    std::vector<LookupEntry> lookups;
    bool has_canonical = false; // 정규화가 받아들여졌을 때만 참이다.
    std::string canonical;
    std::uint64_t hash = 0;
};

// 1 ~ 5단계이며 정규 바이트는 없다.
DocumentReport validate_document(std::span<const std::uint8_t> document, std::int32_t expected_kind);

// validate_document 에 더해, 지금 운영에서 받지 않는 규칙까지 거부한다(PRD FR-RULE-07·08).
// 에이전트와 두 후킹 DLL 이 문서를 받아들이기 전에 부른다.
DocumentReport check_enforceable_document(std::span<const std::uint8_t> document, std::int32_t expected_kind);

struct NormalizeRequest {
    std::span<const std::uint8_t> document;
    std::int32_t expected_kind = 0;
    const NormalizeContext& context;
};

// 1 ~ 4단계와 6단계. 5단계와 6단계의 경고를 문서 순서로 합친다(BR-2).
DocumentReport normalize_document(const NormalizeRequest& request);

// 같은 정규화에 RULE-002 정책 컴파일러가 읽는 모델을 더한 것이다. 보고서가 거부이면 모델은 비어 있다.
struct NormalizedDocument {
    DocumentReport report;
    RuleDocument document;
};

NormalizedDocument normalize_keeping_model(const NormalizeRequest& request);

} // namespace purplex_rules
