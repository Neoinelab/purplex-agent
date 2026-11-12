namespace Purplex.Agent.Core.Logging;

/// <summary>RPC 파이프 입력이 남기는 로그의 종류. 빈도 제한을 종류마다 따로 센다(RPC-001 BR-66).</summary>
public enum RpcLogKind
{
    UnreadableLine,
    ConnectionPid,
    ForeignPid,
    ManagementOverflow,
    HashCheck,
    Applied,
    Mismatch,
    Rejected,
    LargeSequence,
    DllCounters,
}
