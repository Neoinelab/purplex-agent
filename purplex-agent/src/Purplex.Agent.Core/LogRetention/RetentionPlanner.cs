namespace Purplex.Agent.Core.LogRetention;

/// <summary>보통 정리 계획(BR-10~BR-12). 파일을 만지지 않고 처리 순서와 할 일만 정한다.</summary>
public static class RetentionPlanner
{
    /// <summary>처리 순서대로 돌려준다. 그대로 둘 파일도 Keep으로 들어간다.</summary>
    public static IReadOnlyList<RetentionStep> Regular(IReadOnlyList<RetentionTarget> targets, DateOnly today, RetentionPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(policy);
        return [.. InOrder(targets).Select(target => new RetentionStep(target, ActionFor(target, today, policy)))];
    }

    /// <summary>날짜가 오래된 것부터, 같은 날짜는 전체 경로의 대소문자 무시 글자 순서(BR-12). 적극 정리도 같은 순서를 쓴다.</summary>
    public static IEnumerable<RetentionTarget> InOrder(IEnumerable<RetentionTarget> targets) =>
        targets.OrderBy(target => target.Date).ThenBy(target => target.FullPath, StringComparer.OrdinalIgnoreCase);

    private static RetentionAction ActionFor(RetentionTarget target, DateOnly today, RetentionPolicy policy)
    {
        var age = RetentionAge.Of(today, target.Date);
        if (age <= 0)
        {
            return RetentionAction.Keep;
        }

        if (age > policy.RetentionDays)
        {
            return RetentionAction.Delete;
        }

        return !target.IsCompressed && age > policy.CompressAfterDays ? RetentionAction.Compress : RetentionAction.Keep;
    }
}
