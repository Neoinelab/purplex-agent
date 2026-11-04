namespace Purplex.Agent.Core.Rules;

/// <summary>규칙 문서가 가져야 할 kind. 값은 purplex-rules.dll ABI의 PURPLEX_RULES_KIND_*와 같다.</summary>
public enum RuleKind
{
    Any = 0,
    LdapRuleSet = 1,
    RpcRuleSet = 2,
    RpcPlatformFilterSet = 3,
}
