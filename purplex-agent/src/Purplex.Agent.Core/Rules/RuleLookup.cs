namespace Purplex.Agent.Core.Rules;

/// <summary>SID로 풀어야 하는 이름 하나. 풀이는 에이전트가 하고 판정은 하지 않는다.</summary>
public sealed record RuleLookup(RuleLookupKind Kind, string Value);
