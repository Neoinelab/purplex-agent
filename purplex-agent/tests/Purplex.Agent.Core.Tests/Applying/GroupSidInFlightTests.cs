using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.GroupSidSamples;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>조회가 끝나기 전에 다른 문서의 적용이 확인되는 경우의 기록(AGT-002 BR-4·BR-17, 9절 Q6).</summary>
public sealed class GroupSidInFlightTests
{
    private const string Typo = @"CORP\Typo";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    // Scenario: AGT-002/S-31 다른 문서가 확인되는 동안 조회한 새 이름도 바로 알린다
    [Fact]
    [Trait("Scenario", "AGT-002/S-31")]
    public async Task Confirm_WhileDeployLooksUpNewName_WarnsAsSoonAsLookupEnds()
    {
        using var rig = new GroupSidRig();
        rig.Resolver.Found(Helpdesk, OldSid);
        rig.Apply(GroupRules("v1", Helpdesk));
        rig.Resolver.Found(Helpdesk, NewSid);
        rig.RunUntil(600);
        Assert.Equal([NewSid], GroupsOf(rig.LastWritten.Bytes));
        var hold = rig.Resolver.HoldNext(Typo, ScriptedSidResolver.Missing);
        var deploy = Task.Run(() => rig.Build(GroupRules("v2", Helpdesk, Typo)));
        await hold.Entered.WaitAsync(Patience);

        rig.Confirm();
        hold.Release();
        await deploy.WaitAsync(Patience);

        Assert.Equal(Warning(Typo), rig.Warning);
        Assert.Contains(FailedLog(Typo, "이름 없음"), rig.Log.Warnings);
        Assert.Contains(WarnedLog(Typo), rig.Log.Warnings);
    }

    // Scenario: AGT-002/S-31 다른 문서가 확인되는 동안 조회한 새 이름도 바로 알린다
    // 반대쪽 경계다. 조회하는 동안 확인으로 버려진 이름의 늦은 결과는 기록하지 않는다(Q6).
    [Fact]
    [Trait("Scenario", "AGT-002/S-31")]
    public async Task Confirm_WhileLookingUpNameItDrops_DoesNotBringTheWarningBack()
    {
        using var rig = new GroupSidRig();
        rig.Resolver.Found(Helpdesk, OldSid);
        rig.Apply(GroupRules("v1", Helpdesk, Typo));
        Assert.Equal(Warning(Typo), rig.Warning);
        rig.Publish(GroupRules("v2", Helpdesk));
        var hold = rig.Resolver.HoldNext(Typo, ScriptedSidResolver.Missing);
        var lookup = Task.Run(() => rig.Build(GroupRules("v1", Helpdesk, Typo)));
        await hold.Entered.WaitAsync(Patience);

        rig.Confirm();
        hold.Release();
        await lookup.WaitAsync(Patience);

        Assert.Null(rig.Warning);
    }
}
