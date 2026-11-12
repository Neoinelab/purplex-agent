namespace Purplex.Agent.Core.Events;

/// <summary>RPC DLL이 보낸 이벤트 줄 하나(RPC-001 4.3·4.4절). 없는 값의 기본값이 줄 형식의 "없을 때" 값과 같다.</summary>
public sealed record RpcEventEntry
{
    public string Operation { get; init; } = string.Empty;

    public string FunctionName { get; init; } = string.Empty;

    public long ProcessId { get; init; }

    public string ProcessName { get; init; } = string.Empty;

    public string Protocol { get; init; } = string.Empty;

    public string Endpoint { get; init; } = string.Empty;

    public string SourceAddress { get; init; } = string.Empty;

    public string UuidString { get; init; } = string.Empty;

    public int OpNum { get; init; }

    public string ClientName { get; init; } = string.Empty;

    public long AuthnLevel { get; init; } = -1;

    public long AuthnSvc { get; init; } = -1;

    public string SrcPort { get; init; } = string.Empty;

    public string DestAddress { get; init; } = string.Empty;

    public string DstPort { get; init; } = string.Empty;

    public string ClientSid { get; init; } = string.Empty;

    public string User { get; init; } = string.Empty;

    public string Action { get; init; } = string.Empty;

    public string MatchedRuleName { get; init; } = string.Empty;

    public string RulesetHash { get; init; } = string.Empty;

    public string DocumentHash { get; init; } = string.Empty;

    public long ConfigSequence { get; init; }

    public int RuleCount { get; init; }

    public string Reason { get; init; } = string.Empty;

    /// <summary>dll_counters의 누적 수. 다른 줄에서는 0이다(RPC-003 BR-74).</summary>
    public long ConnectionsDropped { get; init; }

    public long EventsLost { get; init; }

    public long OtherLost { get; init; }

    public long DiagnosticsLost { get; init; }

    public long FaultsCaught { get; init; }

    public long NativeEventId { get; init; }

    public long Timestamp { get; init; }
}
