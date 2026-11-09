#include "hook_config.h"

#include <charconv>
#include <optional>
#include <utility>
#include <vector>

#include "document_hash.h"
#include "document_reread.h"
#include "hook_config_format.h"
#include "json_reader.h"
#include "rule_kinds.h"
#include "rule_messages.h"
#include "utf8_text.h"

namespace purplex_rules {

namespace {

std::span<const std::uint8_t> bytes_of(std::string_view text) {
    return std::span<const std::uint8_t>(reinterpret_cast<const std::uint8_t*>(text.data()), text.size());
}

DocumentReport rejected(std::vector<std::string> errors) {
    DocumentReport report;
    report.errors = std::move(errors);
    return report;
}

std::vector<std::string> build_errors(const HookConfigRequest& request) {
    std::vector<std::string> errors = reread_document(request.rule_set, kKindLdap).reasons;
    for (const HookOffsetField& field : kHookOffsetFields) {
        const std::uint32_t value = request.offsets.*field.member;
        if (!hook_offset_allowed(field, value)) {
            errors.push_back(hook_offset_error(field, std::to_string(value)));
        }
    }
    if (request.log_path.empty()) {
        errors.emplace_back(kEmptyLogPathError);
    } else if (first_invalid_utf8(bytes_of(request.log_path))) {
        errors.emplace_back("logPath: 올바른 UTF-8이 아닙니다");
    }
    return errors;
}

// 객체 안 키 하나의 첫 값과 뒤따르는 중복 개수.
struct Member {
    bool present = false;
    NodeIndex value = 0;
    std::size_t copies = 0;
};

Member find_member(const JsonTree& tree, NodeIndex object, std::string_view key) {
    Member member;
    for (NodeIndex at = first_child(object); at < tree.at(object).next; at = tree.at(at + 1).next) {
        if (tree.text(at) != key) {
            continue;
        }
        if (member.present) {
            ++member.copies;
        } else {
            member = Member{true, at + 1, 0};
        }
    }
    return member;
}

std::optional<std::uint32_t> whole_number(std::string_view token) {
    std::uint32_t value = 0;
    const char* end = token.data() + token.size();
    const std::from_chars_result read = std::from_chars(token.data(), end, value);
    if (read.ec != std::errc{} || read.ptr != end) {
        return std::nullopt;
    }
    return value;
}

// 머리 키와 16개 키를 읽어 값을 모은다. 오류는 RULE-001과 같은 "<위치>: <이유>" 줄이다.
class HookConfigReader {
  public:
    explicit HookConfigReader(const JsonTree& tree) : tree_(tree) {}

    void read() {
        const JsonType top = tree_.at(0).type;
        if (top != JsonType::Object) {
            errors_.add(0, std::string("문서: 최상위는 JSON 객체여야 합니다 (") + type_name(top) + ")");
            return;
        }
        check_api_version();
        check_kind();
        read_log_path();
        read_offsets();
        read_rule_set();
    }

    const MessageList& errors() const {
        return errors_;
    }
    const PurplexRulesHookOffsets& offsets() const {
        return offsets_;
    }
    std::string_view log_path() const {
        return tree_.text(log_path_);
    }
    const JsonNode& rule_set() const {
        return tree_.at(rule_set_);
    }

  private:
    // 값이 있고 형식이 맞으면 그 값의 위치를 돌려준다.
    std::optional<NodeIndex> typed_value(const Member& member, std::string_view path, JsonType wanted) {
        for (std::size_t copy = 0; copy < member.copies; ++copy) {
            add(path, "같은 객체 안에 키가 두 번 있습니다");
        }
        if (!member.present) {
            add(path, "필수 키가 없습니다");
            return std::nullopt;
        }
        const JsonType type = tree_.at(member.value).type;
        if (type != wanted) {
            add(path, type_mismatch(type_name(wanted), type));
            return std::nullopt;
        }
        return member.value;
    }

    std::optional<NodeIndex> head_value(std::string_view key, JsonType wanted) {
        return typed_value(find_member(tree_, 0, key), key, wanted);
    }

    void check_api_version() {
        const auto value = head_value("apiVersion", JsonType::String);
        if (value && tree_.text(*value) != kHookApiVersion) {
            add("apiVersion", with_value("알 수 없는 형식 버전입니다", tree_.text(*value)));
        }
    }

    void check_kind() {
        const auto value = head_value("kind", JsonType::String);
        if (value && tree_.text(*value) != kHookConfigKind) {
            add("kind", with_value("후킹 설정 문서가 아닙니다", tree_.text(*value)));
        }
    }

    void read_log_path() {
        const auto value = head_value("logPath", JsonType::String);
        if (!value) {
            return;
        }
        log_path_ = *value;
        if (tree_.text(log_path_).empty()) {
            errors_.add(0, std::string(kEmptyLogPathError));
        }
    }

    void read_offsets() {
        const auto object = head_value("offsets", JsonType::Object);
        if (!object) {
            return;
        }
        for (const HookOffsetField& field : kHookOffsetFields) {
            const std::string path = member_path("offsets", field.key);
            const auto value = typed_value(find_member(tree_, *object, field.key), path, JsonType::Number);
            if (value) {
                read_offset(field, tree_.text(*value));
            }
        }
    }

    void read_offset(const HookOffsetField& field, std::string_view token) {
        const std::optional<std::uint32_t> number = whole_number(token);
        if (number && hook_offset_allowed(field, *number)) {
            offsets_.*field.member = *number;
        } else {
            errors_.add(0, hook_offset_error(field, token));
        }
    }

    void read_rule_set() {
        const auto value = head_value("ruleSet", JsonType::Object);
        if (value) {
            rule_set_ = *value;
        }
    }

    void add(std::string_view path, std::string_view reason) {
        errors_.add(0, at_path(path, reason));
    }

    const JsonTree& tree_;
    MessageList errors_;
    PurplexRulesHookOffsets offsets_{};
    NodeIndex log_path_ = 0;
    NodeIndex rule_set_ = 0;
};

ParsedHookConfig refused(std::vector<std::string> errors) {
    ParsedHookConfig parsed;
    parsed.report = rejected(std::move(errors));
    return parsed;
}

} // namespace

DocumentReport build_hook_config(const HookConfigRequest& request) {
    std::vector<std::string> errors = build_errors(request);
    if (!errors.empty()) {
        return rejected(std::move(errors));
    }
    HookDocumentText text =
            write_hook_document(HookDocumentValues{request.log_path, request.offsets, request.rule_set});
    if (text.overflowed) {
        return rejected(
                {"후킹 설정 문서: 크기가 상한 1048576바이트를 넘었습니다 (" + std::to_string(text.length) +
                 "바이트)"}
        );
    }
    DocumentReport report;
    report.accepted = true;
    report.kind = kKindHookConfig;
    report.has_canonical = true;
    report.canonical = std::move(text.bytes);
    report.hash = document_hash(bytes_of(report.canonical));
    return report;
}

ParsedHookConfig parse_hook_config(std::span<const std::uint8_t> document) {
    const JsonReadResult json = read_json_document(document);
    if (!json.ok) {
        return refused({json.error});
    }
    HookConfigReader reader(json.tree);
    reader.read();
    if (!reader.errors().empty()) {
        return refused(reader.errors().lines(kErrorWord));
    }
    const JsonNode& rule_set = reader.rule_set();
    const std::span<const std::uint8_t> rule_bytes = document.subspan(rule_set.offset, rule_set.text_size);
    const HookDocumentText rebuilt =
            write_hook_document(HookDocumentValues{reader.log_path(), reader.offsets(), rule_bytes});
    std::string mismatch = canonical_mismatch(document, rebuilt.bytes);
    if (!mismatch.empty()) {
        return refused({std::move(mismatch)});
    }
    ParsedHookConfig parsed;
    parsed.report.accepted = true;
    parsed.report.kind = kKindHookConfig;
    parsed.report.hash = document_hash(document);
    parsed.config = std::make_unique<PurplexRulesHookConfig>();
    parsed.config->offsets = reader.offsets();
    parsed.config->log_path = std::string(reader.log_path());
    parsed.config->rule_set.assign(reinterpret_cast<const char*>(rule_bytes.data()), rule_bytes.size());
    return parsed;
}

} // namespace purplex_rules
