namespace Purplex.Agent.Core.Settings;

/// <summary>로그 보관·압축 기간의 허용 범위(LOG-001 BR-1). 상한 3650은 날짜 계산이 넘치지 않게 막는다.</summary>
internal static class RetentionSettingRanges
{
    public static IntRange Days { get; } = new(1, 3650);
}
