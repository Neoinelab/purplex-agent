namespace Purplex.Agent.Core.Events;

/// <summary>DLL이 보낸 이벤트 줄 하나(LDAP-001 4.4절). 없는 값의 기본값이 줄 형식의 "없을 때" 값과 같다.</summary>
public sealed record LdapEventEntry
{
    public string Operation { get; init; } = string.Empty;

    public string SourceIp { get; init; } = string.Empty;

    public string SourcePort { get; init; } = string.Empty;

    public string User { get; init; } = string.Empty;

    public string Dn { get; init; } = string.Empty;

    public string Filter { get; init; } = string.Empty;

    public string Scope { get; init; } = string.Empty;

    public string Oid { get; init; } = string.Empty;

    public IReadOnlyList<string> Attributes { get; init; } = [];

    public string Action { get; init; } = string.Empty;

    public string NewDn { get; init; } = string.Empty;

    public long RequestValueSize { get; init; }

    public string MatchedRuleName { get; init; } = string.Empty;

    public bool Overrode { get; init; }

    public string RulesetHash { get; init; } = string.Empty;

    public string MatchedRuleJson { get; init; } = string.Empty;

    public int ExemptedRuleIndex { get; init; } = -1;

    public string ExemptedRuleName { get; init; } = string.Empty;

    public long NativeEventId { get; init; }

    public long Timestamp { get; init; }

    public long ConfigSequence { get; init; }

    public string DocumentHash { get; init; } = string.Empty;

    public int RuleCount { get; init; }

    public string Reason { get; init; } = string.Empty;
}
