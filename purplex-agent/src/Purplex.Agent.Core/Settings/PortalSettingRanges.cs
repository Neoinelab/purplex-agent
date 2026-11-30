namespace Purplex.Agent.Core.Settings;

/// <summary>포털 설정의 허용 범위(PORTAL-001 BR-1). 초 단위 키 세 개가 같은 상한을 쓴다.</summary>
internal static class PortalSettingRanges
{
    public const int MaxSeconds = 3600;

    public static IntRange Seconds { get; } = new(1, MaxSeconds);

    /// <summary>LogDiskThresholdPercent(PORTAL-003 BR-17).</summary>
    public static IntRange Percent { get; } = new(1, 100);
}
