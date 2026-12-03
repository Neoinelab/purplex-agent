using System.Globalization;
using Purplex.Agent.Core.LogRetention;
using static Purplex.Agent.Core.Tests.Support.RetentionSamples;

namespace Purplex.Agent.Core.Tests.LogRetention;

/// <summary>
/// 나이와 보통 정리 계획(LOG-001 BR-9~BR-12, BR-2). 계약(Core.LogRetention): <c>RetentionAge.Of(today, fileDate)</c>,
/// <c>RetentionPlanner.Regular(targets, today, policy)</c>는 처리 순서대로 <c>RetentionStep(Target, Action)</c>을 돌려준다(그대로 둘 파일도 포함).
/// </summary>
public sealed class RetentionPlanTests
{
    private const string Root = @"C:\ProgramData\PurpleXAgent\";

    private static IReadOnlyList<RetentionStep> Plan(RetentionPolicy policy, DateOnly today, params string[] paths) =>
        RetentionPlanner.Regular([.. paths.Select(path => Target(path))], today, policy);

    private static DateOnly Parse(string text, string format) => DateOnly.ParseExact(text, format, CultureInfo.InvariantCulture);

    // Scenario: LOG-001/S-03 압축 기간이 보관 기간 이상이면 보통 정리는 압축하지 않고 지우기만 한다
    [Fact]
    [Trait("Scenario", "LOG-001/S-03")]
    public void Regular_CompressAfterNotBelowRetention_OnlyDeletes()
    {
        var policy = new RetentionPolicy { RetentionDays = 7, CompressAfterDays = 7 };

        var steps = Plan(policy, Today, Root + @"logs\agent-20261124.log", Root + @"logs\agent-20261125.log");

        Assert.Equal(RetentionAction.Delete, steps.Single(step => step.Target.FullPath.EndsWith("20261124.log", StringComparison.Ordinal)).Action);
        Assert.Equal(RetentionAction.Keep, steps.Single(step => step.Target.FullPath.EndsWith("20261125.log", StringComparison.Ordinal)).Action);
        Assert.DoesNotContain(steps, step => step.Action == RetentionAction.Compress);
    }

    // Scenario: LOG-001/S-08 나이는 오늘 날짜에서 이름의 날짜를 뺀 날 수이다
    [Theory]
    [Trait("Scenario", "LOG-001/S-08")]
    [InlineData("2026-12-02", "20261202", 0)]
    [InlineData("2026-12-02", "20261201", 1)]
    [InlineData("2026-12-02", "20261124", 8)]
    [InlineData("2026-12-02", "20261101", 31)]
    [InlineData("2026-03-01", "20260228", 1)]
    [InlineData("2026-12-02", "20261203", -1)]
    public void Of_TodayAndFileDate_CountsDays(string today, string date, int age)
    {
        Assert.Equal(age, RetentionAge.Of(Parse(today, "yyyy-MM-dd"), Parse(date, "yyyyMMdd")));
    }

    // Scenario: LOG-001/S-09 보통 정리는 나이가 보관 기간보다 크면 지우고 압축 기간보다 크면 압축한다
    [Theory]
    [Trait("Scenario", "LOG-001/S-09")]
    [InlineData(@"logs\agent-20261031.log.gz", RetentionAction.Delete)]
    [InlineData(@"logs\agent-20261101.log", RetentionAction.Delete)]
    [InlineData(@"logs\agent-20261102.log.gz", RetentionAction.Keep)]
    [InlineData(@"logs\agent-20261102.log", RetentionAction.Compress)]
    [InlineData(@"logs\agent-20261124.log", RetentionAction.Compress)]
    [InlineData(@"logs\agent-20261124_001.log", RetentionAction.Compress)]
    [InlineData(@"logs\agent-20261125.log", RetentionAction.Keep)]
    [InlineData(@"logs\agent-20261124.log.gz", RetentionAction.Keep)]
    [InlineData(@"sent-logs\ldap-sent-20261101.log", RetentionAction.Delete)]
    [InlineData(@"sent-logs\rpc-sent-20261124.log", RetentionAction.Compress)]
    public void Regular_AgeAgainstDefaults_PicksAction(string relative, RetentionAction expected)
    {
        var steps = Plan(DefaultPolicy, Today, Root + relative);

        Assert.Equal(expected, Assert.Single(steps).Action);
    }

    // Scenario: LOG-001/S-11 회차는 날짜가 오래된 파일부터, 같은 날짜는 전체 경로 글자 순서로 처리한다
    [Fact]
    [Trait("Scenario", "LOG-001/S-11")]
    public void Regular_MixedList_OrdersByDateThenPath()
    {
        var steps = Plan(
            new RetentionPolicy { RetentionDays = 30, CompressAfterDays = 7 },
            new DateOnly(2026, 12, 4),
            Root + @"sent-logs\rpc-sent-20261101.log",
            Root + @"logs\agent-20261102.log.gz",
            Root + @"logs\agent-20261101.log",
            Root + @"sent-logs\ldap-sent-20261101.log");

        Assert.All(steps, step => Assert.Equal(RetentionAction.Delete, step.Action));
        Assert.Equal(
            [Root + @"logs\agent-20261101.log", Root + @"sent-logs\ldap-sent-20261101.log", Root + @"sent-logs\rpc-sent-20261101.log", Root + @"logs\agent-20261102.log.gz"],
            steps.Select(step => step.Target.FullPath));
    }
}
