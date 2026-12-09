namespace Purplex.Agent.Core.Applying;

/// <summary>미적용 항목과 저장 기록의 이유 값(PORTAL-004 BR-21). 포털이 그대로 읽는 글자다.</summary>
public static class NotAppliedReasons
{
    public const string Waiting = "waiting";
    public const string Fail = "fail";
    public const string TimeOver = "time_over";
    public const string NoResponse = "no_response";
    public const string Rejected = "rejected";
    public const string Skipped = "skipped";
}
