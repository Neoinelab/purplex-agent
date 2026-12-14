#include "canonical_writer.h"

#include <string_view>
#include <vector>

#include "document_limits.h"
#include "json_text.h"
#include "rule_kinds.h"
#include "sid_resolution.h"
#include "time_format.h"
#include "utf8_text.h"

namespace purplex_rules {

namespace {

// JSON 객체 하나를 쓴다. 멤버는 호출자가 쓰는 순서대로 나온다(스펙 4.3 키 순서).
class ObjectWriter {
  public:
    explicit ObjectWriter(BoundedText& out) : out_(out) {
        out_.append("{");
    }
    ObjectWriter(const ObjectWriter&) = delete;
    ObjectWriter& operator=(const ObjectWriter&) = delete;
    // 소멸자가 아니라 명시적으로 닫는다. 덧붙이다 예외가 날 수 있는데 해제 중에 던지면 안 된다.
    void close() {
        out_.append("}");
    }

    BoundedText& key(std::string_view name) {
        if (!first_) {
            out_.append(",");
        }
        first_ = false;
        append_json_string(out_, name);
        out_.append(":");
        return out_;
    }

  private:
    BoundedText& out_;
    bool first_ = true;
};

std::string rule_path(std::size_t index) {
    return "rules[" + std::to_string(index) + "]";
}

class CanonicalWriter {
  public:
    CanonicalWriter(const RuleDocument& document, const NormalizeContext& context, CanonicalOutput& output) :
        document_(document), context_(context), output_(output) {}

    void write() {
        ObjectWriter top(out_);
        append_json_string(top.key("apiVersion"), "purplex/v1");
        append_json_string(top.key("kind"), kind_name(document_.kind));
        write_metadata(top.key("metadata"));
        if (document_.kind == kKindLdap) {
            ObjectWriter settings(top.key("settings"));
            settings.key("debug").append(document_.debug ? "true" : "false");
            write_input_limits(settings);
            settings.close();
        }
        BoundedText& rules = top.key("rules");
        rules.append("[");
        for (std::size_t index = 0; index < document_.rules.size(); ++index) {
            rules.append(index == 0 ? "" : ",");
            write_rule(index);
        }
        rules.append("]");
        top.close();
        if (output_.errors.empty() && out_.overflowed()) {
            output_.errors.add(
                    0,
                    "정규화 문서: 크기가 상한 " + std::to_string(kMaxDocumentBytes) + "바이트를 넘었습니다 (" +
                            std::to_string(out_.length()) + "바이트)"
            );
        }
        if (output_.errors.empty()) {
            output_.bytes = out_.take();
        }
    }

  private:
    // 기본값과 다른 항목만 적고 없으면 키째 뺀다. 그래야 생략한 문서와 기본값만 적은 문서의
    // 바이트·해시가 지금과 같다(LDAP-008 BR-11, BR-12).
    void write_input_limits(ObjectWriter& settings) {
        const InputLimitValues defaults = default_input_limits();
        if (document_.input_limits == defaults) {
            return;
        }
        ObjectWriter limits(settings.key("inputLimits"));
        for (std::size_t index = 0; index < defaults.size(); ++index) {
            if (document_.input_limits[index] != defaults[index]) {
                limits.key(kInputLimitRanges[index].key).append(std::to_string(document_.input_limits[index]));
            }
        }
        limits.close();
    }

    void write_metadata(BoundedText& out) {
        ObjectWriter metadata(out);
        if (document_.version) {
            append_json_string(metadata.key("version"), *document_.version);
        } else {
            metadata.key("version").append("null");
        }
        append_json_string(metadata.key("updatedAt"), utc_text(document_.updated_at.value_or(context_.default_updated_at)));
        if (document_.description) {
            append_json_string(metadata.key("description"), *document_.description);
        }
        metadata.close();
    }

    void write_rule(std::size_t index) {
        const RuleEntry& rule = document_.rules[index];
        ObjectWriter object(out_);
        if (rule.name) {
            append_json_string(object.key("name"), *rule.name);
        }
        if (rule.description) {
            append_json_string(object.key("description"), *rule.description);
        }
        append_json_string(object.key("action"), rule.allow ? "allow" : "block");
        object.key("audit").append(rule.audit ? "true" : "false");
        if (document_.kind == kKindRpc) {
            object.key("verbose").append(rule.verbose ? "true" : "false");
            write_target(object, rule.target);
        }
        if (document_.kind == kKindLdap) {
            write_ldap(object, index);
        } else if (!rule.rpc.empty()) {
            write_rpc_match(object.key("match"), index);
        }
        object.close();
    }

    // 기본값 dll은 적지 않는다. target이 없는 문서의 바이트·해시가 그대로여야 한다(RPC-006 BR-8).
    void write_target(ObjectWriter& object, RuleTarget target) {
        if (target != RuleTarget::Dll) {
            append_json_string(object.key("target"), target == RuleTarget::Platform ? "platform" : "both");
        }
    }

    void write_ldap(ObjectWriter& object, std::size_t index) {
        const RuleEntry& rule = document_.rules[index];
        if (!rule.ldap.empty()) {
            const LdapMatch& match = rule.ldap;
            ObjectWriter out(object.key("match"));
            write_strings(out, "operations", match.operations);
            write_strings(out, "ips", match.ips);
            write_users(out, match.users);
            write_groups(out, match.groups);
            write_text(out, "dn", match.dn);
            write_strings(out, "attributes", match.attributes);
            write_text(out, "oid", match.oid);
            write_text(out, "filter", match.filter);
            write_text(out, "scope", match.scope);
            out.close();
        }
        if (!rule.except.empty()) {
            ObjectWriter out(object.key("except"));
            write_users(out, rule.except.users);
            write_groups(out, rule.except.groups);
            write_strings(out, "ips", rule.except.ips);
            out.close();
        }
    }

    void write_rpc_match(BoundedText& out, std::size_t index) {
        const RpcMatch& match = document_.rules[index].rpc;
        ObjectWriter object(out);
        write_text(object, "uuid", match.uuid);
        if (match.opnum) {
            object.key("opnum").append(std::to_string(*match.opnum));
        }
        write_text(object, "ip", match.ip);
        write_text(object, "protocol", match.protocol);
        if (match.sid) {
            append_json_string(object.key("sid"), resolved_sid(*match.sid, index));
        }
        object.close();
    }

    // BR-54: 표에 없는 별칭은 문서를 거부한다.
    std::string_view resolved_sid(const SidValue& sid, std::size_t index) {
        if (!sid.is_alias) {
            return sid.text;
        }
        const auto found = context_.sids.find(sid.text);
        if (found != context_.sids.end()) {
            return found->second;
        }
        output_.errors.add(0, rule_path(index) + ".match.sid: " + with_value("SID로 바꾸지 못했습니다", sid.text));
        return sid.text;
    }

    void write_strings(ObjectWriter& object, std::string_view key, const std::vector<std::string>& values) {
        if (values.empty()) {
            return;
        }
        BoundedText& out = object.key(key);
        out.append("[");
        for (std::size_t index = 0; index < values.size(); ++index) {
            out.append(index == 0 ? "" : ",");
            append_json_string(out, values[index]);
        }
        out.append("]");
    }

    void write_text(ObjectWriter& object, std::string_view key, const std::optional<std::string>& value) {
        if (value) {
            append_json_string(object.key(key), *value);
        }
    }

    void write_users(ObjectWriter& object, const std::vector<std::string>& users) {
        if (users.empty()) {
            return;
        }
        BoundedText& out = object.key("users");
        out.append("[");
        const std::vector<std::string_view> written = resolved_users(users, context_);
        for (std::size_t index = 0; index < written.size(); ++index) {
            out.append(index == 0 ? "" : ",");
            append_json_string(out, written[index]);
        }
        out.append("]");
    }

    void write_groups(ObjectWriter& object, const std::vector<GroupValue>& groups) {
        if (groups.empty()) {
            return;
        }
        BoundedText& out = object.key("groups");
        out.append("[");
        for (std::size_t index = 0; index < groups.size(); ++index) {
            out.append(index == 0 ? "" : ",");
            append_json_string(out, resolved_group(groups[index], context_));
        }
        out.append("]");
    }
    const RuleDocument& document_;
    const NormalizeContext& context_;
    CanonicalOutput& output_;
    BoundedText out_{kMaxDocumentBytes};
};

} // namespace

CanonicalOutput write_canonical(const RuleDocument& document, const NormalizeContext& context) {
    CanonicalOutput output;
    CanonicalWriter writer(document, context, output);
    writer.write();
    if (output.errors.empty()) {
        add_unresolved_group_warnings(document, context, output.warnings);
    }
    return output;
}

} // namespace purplex_rules
