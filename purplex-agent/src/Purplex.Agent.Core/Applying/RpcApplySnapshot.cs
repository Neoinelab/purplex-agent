namespace Purplex.Agent.Core.Applying;

/// <summary>프로세스 하나의 보고와 받은 시각. 거부가 아니면 이유는 빈 글자다.</summary>
public sealed record RpcProcessReport(RpcProcess Process, string Reason, DateTimeOffset At);

/// <summary>RPC 적용 추적기의 한 순간. 조회의 미적용 항목이 읽는다(PORTAL-004 BR-25).</summary>
public sealed record RpcApplySnapshot
{
    public RpcPublishedDocument? Current { get; init; }

    /// <summary>현재 문서를 쓴 시각.</summary>
    public DateTimeOffset WrittenAt { get; init; }

    public IReadOnlyList<RpcProcess> Applied { get; init; } = [];

    public IReadOnlyList<RpcProcessReport> Rejected { get; init; } = [];

    public IReadOnlyList<RpcProcessReport> Mismatched { get; init; } = [];

    /// <summary>적용 보고 없음 결과.</summary>
    public IReadOnlyList<RpcProcessReport> Unreported { get; init; } = [];
}
