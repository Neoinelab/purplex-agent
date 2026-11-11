#include "event_line.h"

#include <cstddef>
#include <string_view>
#include <utility>

#include "json_line.h"
#include "management_line.h"

namespace purplex_ldap {

namespace {

using purplex_hostkit::JsonLine;

constexpr std::size_t kMaxAttributes = 1024;
// 키 이름과 구두점, 숫자 값의 크기입니다. 줄 버퍼가 커지지 않을 만큼만 넉넉히 잡습니다.
constexpr std::size_t kRequestLineFrame = 512;
constexpr std::size_t kAttributeFrame = 3;

std::size_t expected_request_bytes(const RequestEvent& event) {
    std::size_t total = kRequestLineFrame;
    for (const std::string* text :
         {&event.operation,
          &event.source_ip,
          &event.source_port,
          &event.user,
          &event.dn,
          &event.filter,
          &event.scope,
          &event.oid,
          &event.action,
          &event.new_dn,
          &event.matched_rule_name,
          &event.matched_rule_json,
          &event.exempted_rule_name,
          &event.input_limit}) {
        total += text->size();
    }
    for (const std::string& attribute : event.attributes) {
        total += attribute.size() + kAttributeFrame;
    }
    return total;
}

} // namespace

LineResult build_request_line(const RequestEvent& event) {
    if (event.attributes.size() > kMaxAttributes) {
        return LineResult{};
    }
    JsonLine line(expected_request_bytes(event));
    line.text("Operation", event.operation);
    line.text("SourceIp", event.source_ip);
    line.text("SourcePort", event.source_port);
    line.text("User", event.user);
    line.text("Dn", event.dn);
    line.text("Filter", event.filter);
    line.text("Scope", event.scope);
    line.text("Oid", event.oid);
    line.text_list("Attributes", event.attributes);
    line.text("Action", event.action);
    line.text("NewDn", event.new_dn);
    line.unsigned_number("RequestValueSize", event.request_value_size);
    line.text("MatchedRuleName", event.matched_rule_name);
    line.boolean("Overrode", event.overrode);
    if (event.ruleset_hash.has_value()) {
        line.hash("RulesetHash", *event.ruleset_hash);
    } else {
        line.no_hash("RulesetHash");
    }
    line.text("MatchedRuleJson", event.matched_rule_json);
    line.signed_number("ExemptedRuleIndex", event.exempted_rule_index);
    line.text("ExemptedRuleName", event.exempted_rule_name);
    line.text("InputLimit", event.input_limit);
    line.unsigned_number("NativeEventId", event.native_event_id);
    line.signed_number("Timestamp", event.timestamp);
    std::string finished = line.finish();
    if (finished.empty()) {
        return LineResult{};
    }
    return LineResult{LineStatus::built, std::move(finished)};
}

} // namespace purplex_ldap
