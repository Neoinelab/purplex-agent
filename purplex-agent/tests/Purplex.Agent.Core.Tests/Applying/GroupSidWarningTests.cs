using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.GroupSidSamples;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>조회하지 못한 그룹의 경고 사유와 로그(AGT-002 BR-17~BR-20).</summary>
public sealed class GroupSidWarningTests
{
    private const string Typo = @"CORP\Helpdsk";

    // Scenario: AGT-002/S-14 일시 실패가 3번 연속되면 상태가 warn이 된다
    [Fact]
    [Trait("Scenario", "AGT-002/S-14")]
    public void Status_ThirdTransientFailureInARow_TurnsWarn()
    {
        using var rig = new GroupSidRig();
        rig.Resolver.Unavailable(Helpdesk);
        rig.Apply(GroupRules("v1", Helpdesk));
        rig.Run(30);
        var afterTwo = rig.Warning;

        rig.Run(60);

        Assert.Null(afterTwo);
        Assert.Equal(new HealthStatusLine("warn", Warning(Helpdesk)), HealthStatusLine.From(rig.Reasons.Current));
    }

    // Scenario: AGT-002/S-23 없는 이름은 첫 실패에 바로 상태가 warn이 된다
    [Fact]
    [Trait("Scenario", "AGT-002/S-23")]
    public void Status_DeployWithUnknownName_TurnsWarnAtOnce()
    {
        using var rig = new GroupSidRig();
        rig.Resolver.NotFound(Typo);

        rig.Publish(GroupRules("v1", Typo), ApplyOrigin.PortalDeploy);

        Assert.Equal(new HealthStatusLine("warn", Warning(Typo)), HealthStatusLine.From(rig.Reasons.Current));
    }

    // Scenario: AGT-002/S-23 없는 이름은 첫 실패에 바로 상태가 warn이 된다
    [Fact]
    [Trait("Scenario", "AGT-002/S-23")]
    public void Status_RememberedNameDisappears_TurnsWarnEvenThoughOldSidIsUsed()
    {
        using var rig = new GroupSidRig();
        rig.Resolver.Found(Helpdesk, OldSid);
        rig.Apply(GroupRules("v1", Helpdesk));
        rig.Resolver.NotFound(Helpdesk);

        rig.Run(600);

        Assert.Equal(Warning(Helpdesk), rig.Warning);
        Assert.Equal([OldSid], GroupsOf(rig.LastWritten.Bytes));
    }

    // Scenario: AGT-002/S-15 이름이 10개를 넘으면 나머지는 개수로 적는다
    [Theory]
    [Trait("Scenario", "AGT-002/S-15")]
    [InlineData(10, "")]
    [InlineData(12, " 외 2개")]
    public void Warning_ManyNames_ListsFirstTenInNameOrderAndCountsTheRest(int count, string rest)
    {
        // 대소문자를 섞어 두면 글자 코드 순서로 정렬한 구현은 순서가 달라진다.
        var names = Enumerable.Range(1, count)
            .Select(number => number % 2 == 1 ? $@"CORP\G{number:00}" : $@"CORP\g{number:00}")
            .ToArray();
        using var rig = new GroupSidRig();

        rig.Publish(GroupRules("v1", Enumerable.Reverse(names).ToArray()));

        Assert.Equal(Warning(string.Join(", ", names.Take(10)) + rest), rig.Warning);
    }

    // Scenario: AGT-002/S-16 문제가 없어지면 경고를 끈다
    [Theory]
    [Trait("Scenario", "AGT-002/S-16")]
    [InlineData("그 이름의 조회가 성공한다")]
    [InlineData("그 이름이 없는 규칙의 적용이 확인된다")]
    public void Warning_ProblemGone_IsCleared(string what)
    {
        using var rig = new GroupSidRig();
        rig.Resolver.NotFound(Helpdesk);
        rig.Apply(GroupRules("v1", Helpdesk));
        Assert.Equal(Warning(Helpdesk), rig.Warning);

        if (what == "그 이름의 조회가 성공한다")
        {
            rig.Resolver.Found(Helpdesk, NewSid);
            rig.Run(600);
        }
        else
        {
            rig.Apply(GroupRules("v2"));
        }

        Assert.Null(rig.Warning);
        Assert.Empty(rig.Reasons.Current);
    }

    // Scenario: AGT-002/S-27 이름의 제어 문자는 로그와 상태에 그대로 남기지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-27")]
    public void Build_NameWithLineBreak_EscapesItInReasonAndLogs()
    {
        const string Broken = "CORP\\Help\ndesk";
        // RPC-001 BR-67과 같은 방법: 제어 문자는 역슬래시-u 네 자리로 바꾼다.
        const string Shown = @"CORP\Help\u000Adesk";
        using var rig = new GroupSidRig();

        rig.Build(GroupRules("v1", Broken));

        Assert.Equal(Warning(Shown), rig.Warning);
        Assert.Contains(FailedLog(Shown, "이름 없음"), rig.Log.Warnings);
        Assert.DoesNotContain(rig.Log.All, line => line.Contains('\n', StringComparison.Ordinal));
    }

    // Scenario: AGT-002/S-17 같은 실패는 로그를 되풀이하지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-17")]
    public void Log_FiveFailuresThenSuccess_WritesEachLineOnce()
    {
        using var rig = new GroupSidRig(intervalSeconds: 3600);
        rig.Resolver.Unavailable(Helpdesk);
        rig.Apply(GroupRules("v1", Helpdesk));
        rig.Run(450);
        Assert.Equal([0L, 30L, 90L, 210L, 450L], rig.Resolver.SecondsOf(Helpdesk));
        rig.Resolver.Found(Helpdesk, OldSid);

        rig.Run(300);

        Assert.Equal(
            [FailedLog(Helpdesk, "일시 실패"), WarnedLog(Helpdesk)],
            GroupSidLines(rig.Log.Warnings));
        Assert.Equal(
            [RecoveredLog(Helpdesk)],
            GroupSidLines(rig.Log.Infos).Where(line => line != ChangedLog(Helpdesk, "없음", OldSid)));
    }
}
