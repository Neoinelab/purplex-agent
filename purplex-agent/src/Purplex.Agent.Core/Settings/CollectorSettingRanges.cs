namespace Purplex.Agent.Core.Settings;

/// <summary>Collector 정수 키의 허용 범위(COLL-001 4.6절).</summary>
internal static class CollectorSettingRanges
{
    /// <summary>ClusterDiscoveryIntervalSec 상한. 하루보다 긴 묻기 주기는 쓸모가 없다.</summary>
    public const int MaxDiscoverySeconds = 86400;

    public static IntRange TopologySeconds { get; } = new(10, 3600);

    public static IntRange StreamMessages { get; } = new(1, 1000000);

    public static IntRange StreamMinutes { get; } = new(1, 1440);
}
