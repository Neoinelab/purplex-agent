namespace Purplex.Agent.Core.Collector;

/// <summary>스트림 하나에 쓴 수와 닫기 응답(IngestSummary)의 수.</summary>
public sealed record CollectorStreamTally(long Written, long Accepted, long Failed)
{
    /// <summary>L406을 남길 경우: 받은 수와 실패한 수의 합이 쓴 수보다 작거나, 실패한 수가 있음(COLL-001 BR-51).</summary>
    public bool IsShort => Accepted + Failed < Written || Failed > 0;
}

/// <summary>
/// 스트림 교체 판단(COLL-001 BR-51). 한 스트림을 오래 쓰면 노드 사이 부하가 쏠리고 끊긴 연결을 늦게 알아채기 때문이다.
/// 수 상한은 쓰기 바로 뒤에, 수명 상한은 다음 쓰기 전에 본다.
/// </summary>
public sealed record CollectorStreamLimits(int MaxMessages, TimeSpan MaxAge)
{
    public static CollectorStreamLimits From(CollectorTransportSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new CollectorStreamLimits(settings.StreamMaxMessages, TimeSpan.FromMinutes(settings.StreamMaxAgeMinutes));
    }

    public bool CloseAfterWrite(long written) => written >= MaxMessages;

    public bool ReplaceBeforeWrite(DateTimeOffset openedAt, DateTimeOffset now) => now - openedAt >= MaxAge;
}
