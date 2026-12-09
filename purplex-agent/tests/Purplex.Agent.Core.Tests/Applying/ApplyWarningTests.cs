using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>LDAP 규칙 적용 경고를 켜고 끄는 때와 응답 없음 뒤의 늦은 보고(PORTAL-004 BR-6·BR-8·BR-12).</summary>
public sealed class ApplyWarningTests
{
    private static TrackerRig RolledBackAfterNoResponse()
    {
        var rig = TrackerRig.WithPendingB();
        rig.Run(40);
        return rig;
    }

    // Scenario: PORTAL-004/S-07 응답 없음 경고는 다음 새 문서가 확인될 때까지 남는다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-07")]
    [InlineData("confirm rollback", TrackerRig.NoResponse)]
    [InlineData("publish new", TrackerRig.NoResponse)]
    [InlineData("publish and confirm new", null)]
    public void Warning_AfterNoResponse_StaysUntilNextNewDocumentIsConfirmed(string step, string? warning)
    {
        var rig = RolledBackAfterNoResponse();
        Assert.Equal(TrackerRig.NoResponse, rig.Warning);

        if (step == "confirm rollback")
        {
            rig.Confirm(Documents.A, 12);
        }
        else
        {
            rig.Tracker.Publish(Documents.C, ApplyOrigin.OperatorEdit);
            if (step == "publish and confirm new")
            {
                rig.Confirm(Documents.C, 13);
            }
        }

        Assert.Equal(warning, rig.Warning);
    }

    // Scenario: PORTAL-004/S-08 응답 없음 뒤 늦게 온 보고는 성공이 아니고 되돌린 문서를 한 번만 다시 쓴다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-08")]
    public void HandleReport_TwoLateReportsAfterNoResponse_RewritesRolledBackDocumentOnce()
    {
        var rig = RolledBackAfterNoResponse();
        var writes = rig.Effects.Writes.Count;

        rig.Confirm(Documents.B, 10);
        rig.Confirm(Documents.B, 11);

        Assert.Equal(Documents.A, rig.Tracker.LastApplied);
        Assert.Equal("A13", rig.Written(writes));
        Assert.Equal(ApplyOrigin.Rollback, rig.Tracker.Pending!.Origin);
        Assert.Equal(TrackerRig.NoResponse, rig.Warning);
    }

    // Scenario: PORTAL-004/S-09 되돌린 문서가 응답하지 않아도 더 되돌리지 않고 앞선 사유를 지킨다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-09")]
    [InlineData("none", "warn", TrackerRig.NoResponse)]
    [InlineData("rejection", "fail", null)]
    [InlineData("no_response", "warn", TrackerRig.NoResponse)]
    public void CheckTimeout_RolledBackDocumentSilent_RewritesButDoesNotRollBackAndKeepsReason(
        string before, string status, string? warning)
    {
        var rejection = TrackerRig.RejectedText(8, Documents.B, "bad");
        var rig = new TrackerRig(firstSequence: 12);
        if (before == "rejection")
        {
            rig.Reasons.Set(StatusReasonSlot.RulesNotApplied, rejection);
        }
        else if (before == "no_response")
        {
            rig.Reasons.Set(StatusReasonSlot.RulesApplyWarning, TrackerRig.NoResponse);
        }

        rig.Tracker.Publish(Documents.A, ApplyOrigin.Rollback);

        rig.Run(40);

        Assert.Equal("A12 A13 A14 A15", rig.Written(0));
        Assert.Equal(0, rig.Effects.RestoreCalls);
        Assert.Equal(status, HealthStatusLine.From(rig.Reasons.Current).Status);
        Assert.Equal(before == "rejection" ? rejection : null, rig.Reason);
        if (warning is not null)
        {
            Assert.Equal(warning, rig.Warning);
        }
    }

    // Scenario: PORTAL-004/S-26 기록은 포털 배포와 운영자 편집의 확인으로만 지워진다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-26")]
    [InlineData("시작", ApplyOrigin.Startup, false)]
    [InlineData("되돌림", ApplyOrigin.Rollback, false)]
    [InlineData("포털 배포", ApplyOrigin.PortalDeploy, true)]
    [InlineData("포털 배포(선적재)", ApplyOrigin.PortalDeploy, true)]
    [InlineData("운영자 편집", ApplyOrigin.OperatorEdit, true)]
    public void HandleReport_ConfirmedDocument_ClearsStoredRecordOnlyForDeployAndOperatorEdit(
        string label, ApplyOrigin source, bool cleared)
    {
        var stored = new NotAppliedRecord
        {
            Reason = "no_response",
            ProcessId = 712,
            Attempts = 4,
            Detail = "LDAP DLL이 같은 규칙을 4번 써도 응답하지 않았습니다 (일련번호 8~11, 해시 h)",
            OccurredAt = new DateTimeOffset(2026, 12, 8, 9, 0, 40, TimeSpan.Zero),
            Sequence = 11,
            DocumentHash = "h",
        };
        var rig = new TrackerRig(firstSequence: 1, connected: true, stored);
        rig.Tracker.Publish(Documents.C, source);

        rig.Confirm(Documents.C, 1);

        Assert.NotEmpty(label);
        Assert.Equal(cleared ? null : stored, rig.Store.Stored);
        Assert.Equal(cleared ? null : stored, rig.Tracker.Snapshot.LastFailure);
    }

    // Scenario: PORTAL-004/S-25 거부로 되돌린 기록은 다시 시작한 뒤의 조회에도 보인다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-25")]
    public void HandleReport_RejectionWithRollback_SavesRejectedRecord()
    {
        var rig = TrackerRig.WithPendingB();

        rig.Reject(Documents.B, 8, "bad");

        Assert.Equal(
            new NotAppliedRecord
            {
                Reason = "rejected",
                ProcessId = null,
                Attempts = 1,
                Detail = $"LDAP DLL이 규칙을 거부했습니다 (일련번호 8, 해시 {Documents.B.DocumentHash}): bad",
                OccurredAt = rig.Clock.GetUtcNow(),
                Sequence = 8,
                DocumentHash = Documents.B.DocumentHash,
            },
            rig.Store.Stored);
    }
}
