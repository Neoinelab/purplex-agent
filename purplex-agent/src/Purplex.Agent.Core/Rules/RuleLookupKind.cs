namespace Purplex.Agent.Core.Rules;

/// <summary>DLL이 알려 주는 조회 대상 종류. 값은 ABI의 PURPLEX_RULES_LOOKUP_*와 같다.</summary>
public enum RuleLookupKind
{
    AccountName = 1,
    SddlAlias = 2,
    UserName = 3,
}
