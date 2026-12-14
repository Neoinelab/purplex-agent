#include "document_check.h"

#include <string_view>
#include <utility>

#include "document_hash.h"
#include "document_head.h"
#include "json_reader.h"
#include "rule_reader.h"
#include "time_format.h"

namespace purplex_rules {

namespace {

// 1 ~ 4단계의 결과. 반환 시점에 JSON 트리는 사라지고 모델만 남는다.
struct Analysis {
    bool passed = false;
    MessageList errors;
    MessageList warnings;
    RuleDocument document;
};

Analysis analyze(std::span<const std::uint8_t> bytes, std::int32_t expected_kind) {
    Analysis analysis;
    ReadDocument read;
    {
        const JsonReadResult json = read_json_document(bytes);
        if (!json.ok) {
            analysis.errors.add(0, json.error);
            return analysis;
        }
        const DocumentHead head = read_document_head(json.tree, expected_kind, analysis.errors);
        if (!analysis.errors.empty()) {
            return analysis;
        }
        const std::string_view source(reinterpret_cast<const char*>(bytes.data()), bytes.size());
        read = read_rule_document(ReadInput{json.tree, source, head});
    }
    if (!read.errors.empty()) {
        analysis.errors = std::move(read.errors);
        return analysis;
    }
    check_policy(read.document, analysis.errors);
    if (!analysis.errors.empty()) {
        return analysis;
    }
    analysis.passed = true;
    analysis.warnings = std::move(read.warnings);
    analysis.document = std::move(read.document);
    return analysis;
}

DocumentReport rejected(const MessageList& errors) {
    DocumentReport report;
    report.errors = errors.lines(kErrorWord);
    return report;
}

DocumentReport accepted(const RuleDocument& document, const MessageList& warnings) {
    DocumentReport report;
    report.accepted = true;
    report.warnings = warnings.lines(kWarningWord);
    report.kind = document.kind;
    report.version = document.version;
    if (document.updated_at) {
        report.updated_at = utc_text(*document.updated_at);
    }
    report.rule_count = document.rules.size();
    report.lookups = lookup_list(document);
    return report;
}

} // namespace

DocumentReport validate_document(std::span<const std::uint8_t> document, std::int32_t expected_kind) {
    const Analysis analysis = analyze(document, expected_kind);
    return analysis.passed ? accepted(analysis.document, analysis.warnings) : rejected(analysis.errors);
}

DocumentReport check_enforceable_document(std::span<const std::uint8_t> document, std::int32_t expected_kind) {
    const Analysis analysis = analyze(document, expected_kind);
    if (!analysis.passed) {
        return rejected(analysis.errors);
    }
    MessageList errors;
    check_enforceable_rules(analysis.document, errors);
    return errors.empty() ? accepted(analysis.document, analysis.warnings) : rejected(errors);
}

DocumentReport normalize_document(const NormalizeRequest& request) {
    return normalize_keeping_model(request).report;
}

NormalizedDocument normalize_keeping_model(const NormalizeRequest& request) {
    NormalizedDocument normalized;
    Analysis analysis = analyze(request.document, request.expected_kind);
    if (!analysis.passed) {
        normalized.report = rejected(analysis.errors);
        return normalized;
    }
    CanonicalOutput output = write_canonical(analysis.document, request.context);
    if (!output.errors.empty()) {
        normalized.report = rejected(output.errors);
        return normalized;
    }
    DocumentReport& report = normalized.report;
    report = accepted(analysis.document, MessageList::merged(analysis.warnings, output.warnings));
    report.updated_at = utc_text(analysis.document.updated_at.value_or(request.context.default_updated_at));
    report.has_canonical = true;
    report.canonical = std::move(output.bytes);
    report.hash = document_hash(
            std::span<const std::uint8_t>(
                    reinterpret_cast<const std::uint8_t*>(report.canonical.data()), report.canonical.size()
            )
    );
    normalized.document = std::move(analysis.document);
    return normalized;
}

} // namespace purplex_rules
