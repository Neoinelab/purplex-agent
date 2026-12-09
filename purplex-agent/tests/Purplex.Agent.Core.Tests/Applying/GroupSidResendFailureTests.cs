using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.GroupSidSamples;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>다시 보낸 문서가 실패해도 앞선 알림과 배포 시각을 지키는지(AGT-002 BR-9).</summary>
public sealed class GroupSidResendFailureTests
{
    private static GroupSidRig AppliedWithOldSid()
    {
        var rig = new GroupSidRig();
        rig.Resolver.Found(Helpdesk, OldSid);
        rig.Apply(GroupRules("v1", Helpdesk));
        return rig;
    }

    // 정기 조회 시각까지 가서 SID가 바뀐 문서를 다시 보내게 한다.
    private static void ResendAt600(GroupSidRig rig)
    {
        rig.Resolver.Found(Helpdesk, NewSid);
        rig.RunUntil(600);
        Assert.Equal(ApplyOrigin.SidRefresh, rig.Tracker.Pending!.Origin);
    }

    private static void FailResend(GroupSidRig rig, string failure)
    {
        switch (failure)
        {
            case "거부":
                rig.Reject();
                break;
            case "해시 불일치":
                rig.ConfirmWithWrongHash();
                break;
            default:
                rig.Run(40);
                break;
        }
    }

    // Scenario: AGT-002/S-28 다시 보내기가 실패해도 앞선 실패 알림은 남는다
    [Theory]
    [Trait("Scenario", "AGT-002/S-28")]
    [InlineData(ApplyOrigin.PortalDeploy, "거부")]
    [InlineData(ApplyOrigin.OperatorEdit, "거부")]
    [InlineData(ApplyOrigin.PortalDeploy, "응답 없음")]
    [InlineData(ApplyOrigin.PortalDeploy, "해시 불일치")]
    public void Fail_ResentDocument_KeepsEarlierReasonAndRecord(ApplyOrigin origin, string resendFailure)
    {
        using var rig = AppliedWithOldSid();
        rig.Publish(GroupRules("v2", Helpdesk), origin);
        rig.Reject();
        rig.Confirm();
        var reasons = rig.Reasons.Current;
        var record = rig.Store.Stored;
        Assert.NotNull(rig.Reasons.Get(StatusReasonSlot.RulesNotApplied));
        Assert.NotNull(record);
        ResendAt600(rig);
        var resent = rig.Tracker.Pending!.Document.DocumentHash;

        FailResend(rig, resendFailure);
        // 거부와 응답 없음은 되돌린 문서를 쓰므로 그 확인까지 받는다. 해시 불일치는 되돌리지 않는다.
        if (rig.Tracker.Pending is not null)
        {
            rig.Confirm();
        }

        Assert.Equal(reasons, rig.Reasons.Current);
        Assert.Equal(record, rig.Store.Stored);
        Assert.Equal(record, rig.Tracker.Snapshot.LastFailure);
        // 알림은 바꾸지 않아도 다시 보낸 문서의 실패는 로그에 남는다.
        Assert.Contains(
            rig.Log.Warnings.Concat(rig.Log.Errors),
            line => line.Contains(resent, StringComparison.Ordinal));
    }

    // Scenario: AGT-002/S-29 다시 보내기의 실패 뒤 되돌려도 마지막 규칙 배포 시각은 그대로다
    [Theory]
    [Trait("Scenario", "AGT-002/S-29")]
    [InlineData("거부")]
    [InlineData("응답 없음")]
    public void Rollback_AfterFailedResend_KeepsLastDeploymentTime(string resendFailure)
    {
        using var rig = AppliedWithOldSid();
        var deployedAt = rig.Ledger.Read(EventOrigin.Ldap)!.WrittenAt;
        ResendAt600(rig);
        var writes = rig.Writes;

        FailResend(rig, resendFailure);

        Assert.True(rig.Writes > writes);
        Assert.Equal([OldSid], GroupsOf(rig.LastWritten.Bytes));
        Assert.Equal(deployedAt, rig.Ledger.Read(EventOrigin.Ldap)!.WrittenAt);
    }

    // Scenario: AGT-002/S-29 다시 보내기의 실패 뒤 되돌려도 마지막 규칙 배포 시각은 그대로다
    [Fact]
    [Trait("Scenario", "AGT-002/S-29")]
    public void Rollback_AfterLateConfirmationOfResend_KeepsLastDeploymentTime()
    {
        using var rig = AppliedWithOldSid();
        var deployedAt = rig.Ledger.Read(EventOrigin.Ldap)!.WrittenAt;
        ResendAt600(rig);
        var resent = rig.Tracker.Pending!;
        rig.Run(40);
        rig.Confirm();
        var writes = rig.Writes;

        // 응답 없음으로 끝난 다시 보내기를 DLL이 뒤늦게 확인하면 되돌린 문서를 한 번 더 쓴다.
        rig.Run(5);
        rig.Tracker.HandleReport(LdapEvents.ConfigUpdated(
            (long)resent.Sequence, resent.Document.DocumentHash, resent.Document.RulesetHash, resent.Document.RuleCount));

        Assert.Equal(writes + 1, rig.Writes);
        Assert.Equal(deployedAt, rig.Ledger.Read(EventOrigin.Ldap)!.WrittenAt);
    }
}
