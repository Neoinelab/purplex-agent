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

    public int ExemptedRuleIndex { get; init; } = -1;

    public string ExemptedRuleName { get; init; } = string.Empty;

    /// <summary>입력 상한을 넘어 막힌 요청이면 상한 이름, 아니면 빈 문자열(LDAP-004 BR-1).</summary>
    public string InputLimit { get; init; } = string.Empty;

    public long ConnectionsDropped { get; init; }

    public long EventsLost { get; init; }

    public long OtherLost { get; init; }

    public long DiagnosticsLost { get; init; }

    public long FaultsCaught { get; init; }

    /// <summary>DLL이 기록을 남기지 못한 연결 요청의 누적 수(LDAP-007 BR-17).</summary>
    public long UnrecordedConnections { get; init; }

    public long NativeEventId { get; init; }

    public long Timestamp { get; init; }

    public long ConfigSequence { get; init; }

    public string DocumentHash { get; init; } = string.Empty;

    public int RuleCount { get; init; }

    public string Reason { get; init; } = string.Empty;
}
