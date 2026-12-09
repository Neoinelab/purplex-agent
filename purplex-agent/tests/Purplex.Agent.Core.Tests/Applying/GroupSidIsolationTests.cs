using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.GroupSidSamples;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>다시 조회가 다른 알림을 지우지 않고 겹쳐 돌지 않는지(AGT-002 BR-9·BR-13).</summary>
public sealed class GroupSidIsolationTests
{
    private const string ThirdSid = "S-1-5-21-1-2-3-1200";

    private static GroupSidRig AppliedWithOldSid()
    {
        var rig = new GroupSidRig();
        rig.Resolver.Found(Helpdesk, OldSid);
        rig.Apply(GroupRules("v1", Helpdesk));
        return rig;
    }

    // Scenario: AGT-002/S-25 다시 보내기가 확인돼도 거부된 배포의 알림은 남는다
    [Theory]
    [Trait("Scenario", "AGT-002/S-25")]
    [InlineData(ApplyOrigin.PortalDeploy, "거부")]
    [InlineData(ApplyOrigin.OperatorEdit, "거부")]
    [InlineData(ApplyOrigin.PortalDeploy, "응답 없음")]
    [InlineData(ApplyOrigin.PortalDeploy, "응답 없음, 다시 보내기도 한 번 다시 씀")]
    public void Confirm_ResentDocument_KeepsEarlierFailureNotices(ApplyOrigin origin, string failure)
    {
        using var rig = AppliedWithOldSid();
        rig.Publish(GroupRules("v2", Helpdesk), origin);
        if (failure == "거부")
        {
            rig.Reject();
        }
        else
        {
            rig.Run(40);
        }

        rig.Confirm();
        var reasons = rig.Reasons.Current;
        var record = rig.Store.Stored;
        Assert.NotEmpty(reasons);
        rig.Resolver.Found(Helpdesk, NewSid);
        // 정기 조회 시각에서 멈춰야 다시 보낸 문서가 아직 보고를 기다린다.
        rig.RunUntil(600);
        Assert.Equal([NewSid], GroupsOf(rig.LastWritten.Bytes));
        if (failure.EndsWith("한 번 다시 씀", StringComparison.Ordinal))
        {
            rig.Run(10);
        }

        rig.Confirm();

        Assert.Equal(reasons, rig.Reasons.Current);
        Assert.Equal(record, rig.Store.Stored);
        Assert.Equal(record, rig.Tracker.Snapshot.LastFailure);
    }

    // Scenario: AGT-002/S-25 다시 보내기가 확인돼도 거부된 배포의 알림은 남는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-25")]
    public void Confirm_ResentDocumentAfterFailedResend_ClearsWhatTheResendLeft()
    {
        using var rig = AppliedWithOldSid();
        rig.Resolver.Found(Helpdesk, NewSid);
        rig.Run(600);
        rig.Reject();
        rig.Confirm();
        Assert.NotEmpty(rig.Reasons.Current);
        rig.Resolver.Found(Helpdesk, ThirdSid);
        rig.Run(600);
        Assert.Equal([ThirdSid], GroupsOf(rig.LastWritten.Bytes));

        rig.Confirm();

        Assert.Empty(rig.Reasons.Current);
        Assert.Null(rig.Tracker.Snapshot.LastFailure);
    }

    // Scenario: AGT-002/S-26 앞의 조회가 끝나지 않았으면 이번 차례를 건너뛴다
    [Fact]
    [Trait("Scenario", "AGT-002/S-26")]
    public async Task RunDue_PreviousLookupStillRunning_StartsNoNewLookup()
    {
        using var rig = AppliedWithOldSid();
        rig.Run(599);
        var hold = rig.Resolver.HoldNext(ScriptedSidResolver.Resolved(OldSid));
        rig.Clock.Advance(TimeSpan.FromSeconds(1));
        var first = Task.Run(rig.Refresher.RunDue);
        await hold.Entered.WaitAsync(TimeSpan.FromSeconds(10));
        var lookups = rig.Resolver.CountOf(Helpdesk);
        rig.Clock.Advance(TimeSpan.FromSeconds(600));

        await Task.Run(rig.Refresher.RunDue).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(lookups, rig.Resolver.CountOf(Helpdesk));
        // 앞의 조회가 끝나면 다음 차례는 다시 조회한다.
        hold.Release();
        await first.WaitAsync(TimeSpan.FromSeconds(10));
        rig.Run(600);
        Assert.True(rig.Resolver.CountOf(Helpdesk) > lookups);
    }
}
