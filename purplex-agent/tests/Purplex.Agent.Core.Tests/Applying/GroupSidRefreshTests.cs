using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.GroupSidSamples;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>주기적 다시 조회가 다시 보낼지 정하는 규칙(AGT-002 BR-5~BR-12).</summary>
public sealed class GroupSidRefreshTests
{
    private const string ThirdSid = "S-1-5-21-1-2-3-1200";

    private static GroupSidRig AppliedWithOldSid()
    {
        var rig = new GroupSidRig();
        rig.Resolver.Found(Helpdesk, OldSid);
        rig.Apply(GroupRules("v1", Helpdesk));
        return rig;
    }

    // SID가 바뀌어 다시 보낸 문서가 거부되고, 되돌린 문서까지 확인된 상태다.
    private static GroupSidRig RejectedAndRolledBack()
    {
        var rig = AppliedWithOldSid();
        rig.Resolver.Found(Helpdesk, NewSid);
        rig.Run(600);
        Assert.Equal([NewSid], GroupsOf(rig.LastWritten.Bytes));
        rig.Reject();
        rig.Confirm();
        return rig;
    }

    // Scenario: AGT-002/S-05 SID가 그대로면 아무것도 쓰지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-05")]
    public void RunDue_SameSidAfterInterval_WritesNothingAndLogsNothing()
    {
        using var rig = AppliedWithOldSid();
        var writes = rig.Writes;
        var lines = rig.Log.All.Count;

        rig.Run(600);

        Assert.Equal([0L, 600L], rig.Resolver.SecondsOf(Helpdesk));
        Assert.Equal(writes, rig.Writes);
        Assert.Equal(lines, rig.Log.All.Count);
    }

    // Scenario: AGT-002/S-08 실패한 문서와 해시가 같으면 다시 보내지 않는다
    [Theory]
    [Trait("Scenario", "AGT-002/S-08")]
    [InlineData("거부")]
    [InlineData("해시 불일치")]
    [InlineData("응답 없음")]
    public void RunDue_ResentDocumentFailed_DoesNotSendSameHashAgain(string failure)
    {
        using var rig = AppliedWithOldSid();
        rig.Resolver.Found(Helpdesk, NewSid);
        rig.Run(600);
        Assert.Equal([NewSid], GroupsOf(rig.LastWritten.Bytes));
        if (failure == "거부")
        {
            rig.Reject();
            rig.Confirm();
        }
        else if (failure == "해시 불일치")
        {
            rig.ConfirmWithWrongHash();
        }
        else
        {
            rig.Run(40);
            rig.Confirm();
        }

        Assert.Null(rig.Tracker.Pending);
        var writes = rig.Writes;

        rig.Run(600);

        Assert.Contains(1200L, rig.Resolver.SecondsOf(Helpdesk));
        Assert.Equal(writes, rig.Writes);
    }

    // Scenario: AGT-002/S-08 실패한 문서와 해시가 같으면 다시 보내지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-08")]
    public void RunDue_SidChangesAgainAfterFailure_SendsTheNewHash()
    {
        using var rig = RejectedAndRolledBack();
        rig.Resolver.Found(Helpdesk, ThirdSid);

        rig.Run(600);

        Assert.Equal([ThirdSid], GroupsOf(rig.LastWritten.Bytes));
    }

    // Scenario: AGT-002/S-08 실패한 문서와 해시가 같으면 다시 보내지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-08")]
    public void RunDue_NewDocumentWrittenAfterFailure_ForgetsTheFailedHash()
    {
        using var rig = RejectedAndRolledBack();
        rig.Resolver.Found(Helpdesk, OldSid);
        rig.Apply(GroupRules("v1", Helpdesk));
        rig.Resolver.Found(Helpdesk, NewSid);
        var writes = rig.Writes;

        rig.Run(600);

        Assert.Equal(writes + 1, rig.Writes);
        Assert.Equal([NewSid], GroupsOf(rig.LastWritten.Bytes));
    }

    // Scenario: AGT-002/S-09 적용 보고를 기다리는 동안에는 다시 보내지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-09")]
    public void RunDue_PortalDeployAwaitingReport_PostponesToNextTurn()
    {
        using var rig = AppliedWithOldSid();
        rig.Run(599);
        rig.Publish(GroupRules("v2", Helpdesk), ApplyOrigin.PortalDeploy);
        rig.Resolver.Found(Helpdesk, NewSid);
        var writes = rig.Writes;

        rig.Run(1);

        Assert.Contains(600L, rig.Resolver.SecondsOf(Helpdesk));
        Assert.Equal(writes, rig.Writes);
        Assert.Equal(ApplyOrigin.PortalDeploy, rig.Tracker.Pending!.Origin);

        rig.Confirm();
        rig.Run(600);

        Assert.Equal(writes + 1, rig.Writes);
        Assert.Equal("v2", RuleNameOf(rig.LastWritten.Bytes));
        Assert.Equal([NewSid], GroupsOf(rig.LastWritten.Bytes));
    }

    // Scenario: AGT-002/S-10 조회하는 동안 새 규칙이 배포되면 옛 문서로 덮지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-10")]
    public async Task RunDue_NewRulesDeployedDuringLookup_KeepsNewDocumentAndRemembersNewSid()
    {
        using var rig = AppliedWithOldSid();
        rig.Run(599);
        var hold = rig.Resolver.HoldNext(ScriptedSidResolver.Resolved(NewSid));
        rig.Clock.Advance(TimeSpan.FromSeconds(1));
        var refresh = Task.Run(rig.Refresher.RunDue);
        await hold.Entered.WaitAsync(TimeSpan.FromSeconds(10));
        rig.Resolver.Unavailable(Helpdesk);
        // 조회를 기다리는 중에도 배포는 막히지 않아야 한다. 확인까지 받아 "보고 대기"로 미뤄지는 경우와 구분한다.
        await Task.Run(() => rig.Apply(GroupRules("v2", Helpdesk), ApplyOrigin.PortalDeploy)).WaitAsync(TimeSpan.FromSeconds(10));
        var writes = rig.Writes;

        hold.Release();
        await refresh.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(writes, rig.Writes);
        Assert.Equal("v2", RuleNameOf(rig.LastWritten.Bytes));
        Assert.Equal([NewSid], GroupsOf(rig.Build(GroupRules("v3", Helpdesk)).Bytes));
    }
}
