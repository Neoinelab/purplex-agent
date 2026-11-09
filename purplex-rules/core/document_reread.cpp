#include "document_reread.h"

#include <algorithm>

#include "rule_kinds.h"

namespace purplex_rules {

namespace {

std::size_t first_difference(std::span<const std::uint8_t> left, const std::string& right) {
    const std::size_t shorter = std::min(left.size(), right.size());
    for (std::size_t at = 0; at < shorter; ++at) {
        if (left[at] != static_cast<std::uint8_t>(right[at])) {
            return at;
        }
    }
    return shorter;
}

RereadDocument refused(std::vector<std::string> reasons) {
    RereadDocument reread;
    reread.normalized.report.errors = reasons;
    reread.verdict = RereadVerdict{false, std::move(reasons)};
    return reread;
}

} // namespace

std::string canonical_mismatch(std::span<const std::uint8_t> document, const std::string& rebuilt) {
    const std::size_t differs = first_difference(document, rebuilt);
    if (differs == document.size() && differs == rebuilt.size()) {
        return {};
    }
    return "문서: 정규화 문서가 아닙니다 (offset " + std::to_string(differs) + "에서 다름)";
}

RereadVerdict reread_document(std::span<const std::uint8_t> document, std::int32_t expected_kind) {
    return reread_keeping_model(document, expected_kind).verdict;
}

RereadDocument reread_keeping_model(std::span<const std::uint8_t> document, std::int32_t expected_kind) {
    if (expected_kind != kKindLdap && expected_kind != kKindRpc) {
        return refused({"문서: 재읽기 kind는 1 또는 2여야 합니다 (" + std::to_string(expected_kind) + ")"});
    }
    const NormalizeContext context{};
    NormalizedDocument normalized = normalize_keeping_model(NormalizeRequest{document, expected_kind, context});
    if (!normalized.report.accepted) {
        return refused(std::move(normalized.report.errors));
    }
    std::string mismatch = canonical_mismatch(document, normalized.report.canonical);
    if (!mismatch.empty()) {
        return refused({std::move(mismatch)});
    }
    // 바이트는 입력 그 자체이며 컴파일 결과가 다시 담지 않는다(RULE-002 BR-2).
    normalized.report.has_canonical = false;
    normalized.report.canonical.clear();
    normalized.report.canonical.shrink_to_fit();
    RereadDocument reread;
    reread.verdict.applicable = true;
    reread.normalized = std::move(normalized);
    return reread;
}

} // namespace purplex_rules
