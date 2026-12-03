namespace Purplex.Agent.Core.LogRetention;

/// <summary>나이는 오늘 날짜에서 파일 날짜를 뺀 날 수다. 파일을 고친 시각은 보지 않는다(BR-9).</summary>
public static class RetentionAge
{
    public static int Of(DateOnly today, DateOnly fileDate) => today.DayNumber - fileDate.DayNumber;
}

/// <summary>보통 정리 기준. 두 값의 크기 관계는 검사하지 않는다(BR-2).</summary>
public sealed record RetentionPolicy
{
    public required int RetentionDays { get; init; }

    public required int CompressAfterDays { get; init; }
}

/// <summary>회차가 처음에 읽은 정리 대상 파일 하나.</summary>
public sealed record RetentionTarget
{
    public required string FullPath { get; init; }

    public required DateOnly Date { get; init; }

    public required bool IsCompressed { get; init; }

    public long Length { get; init; }
}

public enum RetentionAction
{
    Keep,
    Compress,
    Delete,
}

public sealed record RetentionStep(RetentionTarget Target, RetentionAction Action);
