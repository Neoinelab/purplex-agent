using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.GroupSidSamples;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>조회 실패 원인에 따른 다시 조회 일정(AGT-002 BR-14·BR-15).</summary>
public sealed class GroupSidRetryTests
{
    // 재시도 간격만 보도록 정기 주기는 750초 밖(허용 상한 3600초)에 둔다.
    private const int NoPeriodicWithinTest = 3600;

    // Scenario: AGT-002/S-11 일시 실패는 간격을 늘려 계속 다시 조회한다
    [Fact]
    [Trait("Scenario", "AGT-002/S-11")]
    public void RunDue_AlwaysTransient_RetriesWithGrowingDelaysThenEveryThreeHundredSeconds()
    {
        using var rig = new GroupSidRig(NoPeriodicWithinTest);
        rig.Resolver.Unavailable(Helpdesk);
        rig.Apply(GroupRules("v1", Helpdesk));

        rig.Run(750);

        Assert.Equal([0L, 30L, 90L, 210L, 450L, 750L], rig.Resolver.SecondsOf(Helpdesk));
    }

    // Scenario: AGT-002/S-11 일시 실패는 간격을 늘려 계속 다시 조회한다
    [Fact]
    [Trait("Scenario", "AGT-002/S-11")]
    public void RunDue_OneOfTwoNamesTransient_RetriesOnlyThatName()
    {
        const string Admins = @"CORP\Admins";
        using var rig = new GroupSidRig(NoPeriodicWithinTest);
        rig.Resolver.Unavailable(Helpdesk);
        rig.Resolver.Found(Admins, NewSid);
        rig.Apply(GroupRules("v1", Helpdesk, Admins));

        rig.Run(210);

        Assert.Equal([0L, 30L, 90L, 210L], rig.Resolver.SecondsOf(Helpdesk));
        Assert.Equal([0L], rig.Resolver.SecondsOf(Admins));
    }

    // Scenario: AGT-002/S-11 일시 실패는 간격을 늘려 계속 다시 조회한다
    [Fact]
    [Trait("Scenario", "AGT-002/S-11")]
    public void RunDue_PeriodicTurnWhileTransient_QueriesTheNameAndCountsItAsAnAttempt()
    {
        // 0, 30, 90초 다음의 재시도는 210초다. 150초의 정기 조회가 네 번째 시도이므로 다음 재시도는 390초가 된다(BR-14).
        using var rig = new GroupSidRig(intervalSeconds: 150);
        rig.Resolver.Unavailable(Helpdesk);
        rig.Apply(GroupRules("v1", Helpdesk));

        rig.Run(300);

        Assert.Equal([0L, 30L, 90L, 150L, 300L], rig.Resolver.SecondsOf(Helpdesk));
    }

    // Scenario: AGT-002/S-12 이름 없음은 주기에만 다시 조회한다
    [Fact]
    [Trait("Scenario", "AGT-002/S-12")]
    public void RunDue_NameNotFound_LooksUpOnlyOnTheInterval()
    {
        using var rig = new GroupSidRig();
        rig.Resolver.NotFound(Helpdesk);
        rig.Apply(GroupRules("v1", Helpdesk));

        rig.Run(1200);

        Assert.Equal([0L, 600L, 1200L], rig.Resolver.SecondsOf(Helpdesk));
    }

    // Scenario: AGT-002/S-12 이름 없음은 주기에만 다시 조회한다
    [Fact]
    [Trait("Scenario", "AGT-002/S-12")]
    public void RunDue_TransientBecomesNotFound_StopsFastRetries()
    {
        using var rig = new GroupSidRig();
        rig.Resolver.Unavailable(Helpdesk);
        rig.Apply(GroupRules("v1", Helpdesk));
        rig.Run(29);
        rig.Resolver.NotFound(Helpdesk);

        rig.Run(571);

        Assert.Equal([0L, 30L, 600L], rig.Resolver.SecondsOf(Helpdesk));
    }
}
