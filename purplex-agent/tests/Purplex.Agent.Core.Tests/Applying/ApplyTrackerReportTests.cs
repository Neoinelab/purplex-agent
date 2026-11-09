using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

public sealed class ApplyTrackerReportTests
{
    // Scenario: LDAP-001/S-45 값이 모두 같은 보고는 확인이다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-45")]
    public void HandleReport_AllValuesMatch_ConfirmsDocumentRecordsHistoryAndClearsReason()
    {
        var rig = new TrackerRig(firstSequence: 7);
        rig.Reasons.Set(StatusReasonSlot.RulesNotApplied, TrackerRig.RejectionPrefix + "이전 실패");
        rig.Tracker.Publish(Documents.A, ApplyOrigin.OperatorEdit);

        var outcome = rig.Confirm(Documents.A, 7);

        Assert.Equal(ApplyResult.Confirmed, outcome.Result);
        Assert.Equal(Documents.A, rig.Tracker.LastApplied);
        Assert.Single(rig.Effects.Recorded);
        Assert.Equal(7UL, rig.Effects.Recorded[0].Sequence);
        Assert.Null(rig.Reason);
    }

    // Scenario: LDAP-001/S-46 일련번호가 같은데 값이 다르면 fail이고 되돌리지 않는다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-46")]
    [InlineData("DocumentHash")]
    [InlineData("RulesetHash")]
    [InlineData("RuleCount")]
    public void HandleReport_SameSequenceDifferentValue_FailsWithoutRollback(string field)
    {
        var rig = new TrackerRig(firstSequence: 7);
        rig.Tracker.Publish(Documents.A, ApplyOrigin.OperatorEdit);
        var report = LdapEvents.ConfigUpdated(7, Documents.A.DocumentHash, Documents.A.RulesetHash, Documents.A.RuleCount);
        report = field switch
        {
            "DocumentHash" => report with { DocumentHash = "other" },
            "RulesetHash" => report with { RulesetHash = "other" },
            _ => report with { RuleCount = 99 },
        };

        rig.Tracker.HandleReport(report);

        Assert.Equal(TrackerRig.RejectionPrefix + "해시 불일치 (일련번호 7)", rig.Reason);
        Assert.Single(rig.Effects.Writes);
        Assert.Equal(0, rig.Effects.RestoreCalls);
        Assert.Null(rig.Tracker.LastApplied);
    }

    // Scenario: LDAP-001/S-52 새 문서가 대기 문서를 대체하고 옛 보고는 무시한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-52")]
    public void HandleReport_ReportForSupersededSequence_IsIgnored()
    {
        var rig = new TrackerRig(firstSequence: 8);
        rig.Tracker.Publish(Documents.B, ApplyOrigin.OperatorEdit);
        rig.Tracker.Publish(Documents.C, ApplyOrigin.OperatorEdit);

        rig.Confirm(Documents.B, 8);

        Assert.Equal(Documents.C, rig.Tracker.Pending!.Document);
        Assert.Equal(9UL, rig.Tracker.Pending.Sequence);
        Assert.Null(rig.Reason);
        Assert.Null(rig.Tracker.LastApplied);
        Assert.Equal(2, rig.Effects.Writes.Count);
    }

    // Scenario: LDAP-001/S-55 되돌린 문서가 확인돼도 fail은 다음 새 문서까지 남는다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-55")]
    [InlineData(ApplyOrigin.Rollback, true)]
    [InlineData(ApplyOrigin.OperatorEdit, false)]
    public void HandleReport_ConfirmedDocument_ClearsRejectionOnlyForNonRollbackOrigin(ApplyOrigin source, bool reasonStays)
    {
        var rig = new TrackerRig(firstSequence: 9);
        rig.Reasons.Set(StatusReasonSlot.RulesNotApplied, TrackerRig.RejectionPrefix + "DLL이 거부함 (일련번호 8, 해시 x): bad");
        rig.Tracker.Publish(Documents.A, source);

        rig.Confirm(Documents.A, 9);

        Assert.Equal(reasonStays, rig.Reason is not null);
    }
}
