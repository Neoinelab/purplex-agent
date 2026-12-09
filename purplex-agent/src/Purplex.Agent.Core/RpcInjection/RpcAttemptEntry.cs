using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>프로세스(PID와 생성 시각) 하나의 시도 기록(PORTAL-004 3.9절).</summary>
public sealed record RpcAttemptEntry
{
    public const int MaxAttempts = 3;

    public required RpcProcess Process { get; init; }

    /// <summary>해제 보고만 온 프로세스는 알 수 없어 0이다.</summary>
    public long CreationTime { get; init; }

    public int Attempts { get; init; }

    public RpcAttemptEnd? Last { get; init; }

    /// <summary>크래시 반복 방지 표시 때문에 건너뛰기로 정한 시각.</summary>
    public DateTimeOffset? SkippedAt { get; init; }

    /// <summary>DLL이 보낸 해제 이유. 보고를 받지 못했으면 null.</summary>
    public string? ReleaseReason { get; init; }

    public DateTimeOffset? ReleasedAt { get; init; }

    /// <summary>
    /// 다시 시도할 수 있는가(BR-46, BR-47). DLL이 대상에 없다고 확신할 수 있는 실패이거나, 성공한 뒤 DLL이 빠진 경우만이다.
    /// 성공한 DLL이 실제로 빠졌는지는 부르는 쪽이 조사 결과로 확인한다.
    /// </summary>
    public bool CanRetry =>
        Attempts < MaxAttempts
        && Last is { Critical: false, ExceptionType: null, Result: { } result }
        && (result.Succeeded || result.IsCertainFailure);
}
