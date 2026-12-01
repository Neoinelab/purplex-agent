namespace Purplex.Agent.Core.Settings;

/// <summary>WAL 정수 키의 허용 범위(PIPE-001 4.7절).</summary>
internal static class WalSettingRanges
{
    public static IntRange Percent { get; } = new(1, 100);

    public static IntRange ProducerCapacity { get; } = new(1, 1048576);

    public static IntRange CommitBatchSize { get; } = new(1, 65536);

    public static IntRange CommitIntervalMs { get; } = new(1, 10000);

    /// <summary>레코드 머리말과 확인 값 24바이트를 빼고도 조각이 100바이트 넘게 남는 값부터 받는다.</summary>
    public static IntRange MaxRecordBytes { get; } = new(128, 65535);

    public static IntRange PendingThreshold { get; } = new(1, 100000000);

    public static IntRange SegmentSizeMB { get; } = new(1, 4096);

    public static IntRange ConsumerRetryMs { get; } = new(100, 600000);
}
