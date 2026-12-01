namespace Purplex.Agent.Core.Health;

/// <summary>두 채널의 큐 숫자에서 대기 수·WAL 크기·지표 값을 계산한다(BR-23, BR-48). 보호가 꺼진 채널(null)은 0이다.</summary>
internal sealed class HealthQueueFigures
{
    private const decimal BytesPerMegabyte = 1_048_576m;

    private readonly ChannelQueueReading? _ldap;
    private readonly ChannelQueueReading? _rpc;

    public HealthQueueFigures(ChannelQueueReading? ldap, ChannelQueueReading? rpc)
    {
        _ldap = ldap;
        _rpc = rpc;
    }

    public long Pending => PendingOf(_ldap) + PendingOf(_rpc);

    /// <summary>두 WAL 폴더의 세그먼트 크기 합(MB). 소수 셋째 자리에서 반올림한다.</summary>
    public double SizeMb => ToMegabytes((_ldap?.SegmentBytes ?? 0) + (_rpc?.SegmentBytes ?? 0));

    public HealthMetricFigures Metrics =>
        new(PendingOf(_ldap), PendingOf(_rpc), ToMegabytes(_ldap?.SegmentBytes ?? 0), _ldap?.WriteErrors ?? 0);

    private static long PendingOf(ChannelQueueReading? reading) =>
        reading is null ? 0 : reading.MemoryQueued + reading.WriteQueued + reading.WalPending;

    private static double ToMegabytes(long bytes) => (double)Math.Round(bytes / BytesPerMegabyte, 2, MidpointRounding.AwayFromZero);
}
