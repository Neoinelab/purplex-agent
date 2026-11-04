#include "policy_compile.h"

#include <cstdint>
#include <span>

#include "axis_builders.h"
#include "document_hash.h"
#include "rule_kinds.h"

namespace purplex_rules {

std::unique_ptr<PurplexRulesPolicy> compile_policy(const PolicySource& source) {
    auto policy = std::make_unique<PurplexRulesPolicy>();
    CompiledRules& rules = policy->rules;
    const RuleDocument& document = source.document;
    rules.kind = document.kind;
    rules.debug = document.kind == kKindLdap && document.debug;
    // BR-3: 입력 전체의 해시이며 곧 에이전트의 정규화 해시다.
    rules.hash = document_hash(
            std::span<const std::uint8_t>(
                    reinterpret_cast<const std::uint8_t*>(source.canonical.data()), source.canonical.size()
            )
    );
    rules.words = words_for(document.rules.size());
    RuleMarks allow(document.rules.size());
    RuleMarks block(document.rules.size());
    for (std::size_t index = 0; index < document.rules.size(); ++index) {
        const RuleEntry& entry = document.rules[index];
        const TextSpan span = index < source.rule_spans.size() ? source.rule_spans[index] : TextSpan{};
        rules.rules.push_back(
                RuleFacts{
                        entry.name.value_or(""),
                        std::string(source.canonical.substr(span.begin, span.length)),
                        entry.audit,
                        document.kind == kKindRpc && entry.verbose
                }
        );
        (entry.allow ? allow : block).mark(static_cast<std::uint16_t>(index));
    }
    rules.allow = allow.marked(rules.words);
    rules.block = block.marked(rules.words);
    if (document.kind == kKindLdap) {
        compile_ldap_axes(document, rules);
    } else {
        compile_rpc_axes(document, rules);
    }
    return policy;
}

} // namespace purplex_rules
