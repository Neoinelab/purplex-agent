#include "hook_config_format.h"

#include "document_limits.h"
#include "json_text.h"
#include "rule_messages.h"

namespace purplex_rules {

namespace {

using Offsets = PurplexRulesHookOffsets;
constexpr HookOffsetRule kPosition = HookOffsetRule::Position;

std::string_view rule_reason(HookOffsetRule rule) {
    switch (rule) {
    case HookOffsetRule::SearchVersion:
        return "1 또는 2여야 합니다";
    case HookOffsetRule::ExtendedVersion:
        return "4 또는 5여야 합니다";
    default:
        return "함수 위치는 1~4294967295여야 합니다";
    }
}

std::string_view text_of(std::span<const std::uint8_t> bytes) {
    return std::string_view(reinterpret_cast<const char*>(bytes.data()), bytes.size());
}

void write_offsets(BoundedText& out, const PurplexRulesHookOffsets& offsets) {
    out.append("{");
    bool first = true;
    for (const HookOffsetField& field : kHookOffsetFields) {
        out.append(first ? "" : ",");
        first = false;
        append_json_string(out, field.key);
        out.append(":");
        out.append(std::to_string(offsets.*field.member));
    }
    out.append("}");
}

} // namespace

const std::array<HookOffsetField, kHookOffsetCount> kHookOffsetFields = {{
        {"addRequest", &Offsets::add_request, kPosition},
        {"delRequest", &Offsets::del_request, kPosition},
        {"modifyRequest", &Offsets::modify_request, kPosition},
        {"modifyDNRequest", &Offsets::modify_dn_request, kPosition},
        {"compareRequest", &Offsets::compare_request, kPosition},
        {"searchRequest", &Offsets::search_request, kPosition},
        {"searchRequestVersion", &Offsets::search_request_version, HookOffsetRule::SearchVersion},
        {"extendedRequest", &Offsets::extended_request, kPosition},
        {"extendedRequestVersion", &Offsets::extended_request_version, HookOffsetRule::ExtendedVersion},
        {"init", &Offsets::init, kPosition},
        {"cleanup", &Offsets::cleanup, kPosition},
        {"setSecurityContextAtts", &Offsets::set_security_context_atts, kPosition},
        {"getUserNameA", &Offsets::get_user_name_a, kPosition},
        {"getUserSIDFromCurrentToken", &Offsets::get_user_sid_from_current_token, kPosition},
        {"impersonateAnyClient", &Offsets::impersonate_any_client, kPosition},
        {"unImpersonateAnyClient", &Offsets::un_impersonate_any_client, kPosition},
}};

bool hook_offset_allowed(const HookOffsetField& field, std::uint32_t value) {
    switch (field.rule) {
    case HookOffsetRule::SearchVersion:
        return value == 1 || value == 2;
    case HookOffsetRule::ExtendedVersion:
        return value == 4 || value == 5;
    default:
        return value != 0;
    }
}

std::string hook_offset_error(const HookOffsetField& field, std::string_view token) {
    return at_path(member_path("offsets", field.key), with_value(rule_reason(field.rule), token));
}

HookDocumentText write_hook_document(const HookDocumentValues& values) {
    BoundedText out(kMaxDocumentBytes);
    out.append("{\"apiVersion\":");
    append_json_string(out, kHookApiVersion);
    out.append(",\"kind\":");
    append_json_string(out, kHookConfigKind);
    out.append(",\"logPath\":");
    append_json_string(out, values.log_path);
    out.append(",\"offsets\":");
    write_offsets(out, values.offsets);
    out.append(",\"ruleSet\":");
    out.append(text_of(values.rule_set));
    out.append("}");
    HookDocumentText text;
    text.length = out.length();
    text.overflowed = out.overflowed();
    if (!text.overflowed) {
        text.bytes = out.take();
    }
    return text;
}

} // namespace purplex_rules
