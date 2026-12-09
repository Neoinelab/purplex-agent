namespace Purplex.Agent.Core.Applying;

/// <summary>LDAP 문서가 적용되지 않은 마지막 실패 한 건(PORTAL-004 4.3절). 되돌린 경우에는 파일에도 남는다.</summary>
public sealed record NotAppliedRecord
{
    public required string Reason { get; init; }

    /// <summary>기록할 때의 LSASS PID. 몰랐으면 null이다.</summary>
    public long? ProcessId { get; init; }

    public required int Attempts { get; init; }

    public required string Detail { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }

    public required ulong Sequence { get; init; }

    public required string DocumentHash { get; init; }
}
