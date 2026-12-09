using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

public sealed class ApplyTrackerRollbackTests
{
    // 마지막 적용 문서가 A이면 A를 일련번호 7로 쓰고 확인한 뒤 B를 8로 쓴다. 없으면 B를 8로 쓴다.
    private static TrackerRig RigWithPendingB(bool lastIsA, ApplyOrigin source)
    {
        var rig = new TrackerRig(firstSequence: lastIsA ? 7UL : 8UL);
        if (lastIsA)
        {
            rig.PublishAndConfirm(Documents.A);
        }

        rig.Tracker.Publish(Documents.B, source);
        return rig;
    }

    // Scenario: LDAP-001/S-47 DLL이 거부하면 출처별로 처리한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-47")]
    [InlineData(false, ApplyOrigin.Startup, 0, 0)]
    [InlineData(true, ApplyOrigin.OperatorEdit, 0, 1)]
    [InlineData(true, ApplyOrigin.PortalDeploy, 1, 1)]
    public void HandleReport_Rejected_HandlesFileAndMemoryBySource(bool lastIsA, ApplyOrigin source, int restoreCalls, int rollbackWrites)
    {
        var rig = RigWithPendingB(lastIsA, source);
        var writesBefore = rig.Effects.Writes.Count;

        rig.Reject(Documents.B, 8, "bad");

        Assert.Equal(TrackerRig.RejectedText(8, Documents.B, "bad"), rig.Reason);
        Assert.Equal(restoreCalls, rig.Effects.RestoreCalls);
        Assert.Equal(writesBefore + rollbackWrites, rig.Effects.Writes.Count);
        if (rollbackWrites == 1)
        {
            Assert.Equal((Documents.A, 9UL), rig.Effects.Writes[^1]);
            Assert.Equal(ApplyOrigin.Rollback, rig.Tracker.Pending!.Origin);
        }
    }

    // Scenario: LDAP-001/S-47 DLL이 거부하면 출처별로 처리한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-47")]
    public void HandleReport_Rejected_LogsSequenceHashReasonAndRejectionKind()
    {
        var rig = RigWithPendingB(lastIsA: false, ApplyOrigin.Startup);

        rig.Reject(Documents.B, 8, "bad");

        Assert.Contains(rig.Log.All, line =>
            line.Contains('8', StringComparison.Ordinal)
            && line.Contains(Documents.B.DocumentHash, StringComparison.Ordinal)
            && line.Contains("bad", StringComparison.Ordinal)
            && line.Contains("거부", StringComparison.Ordinal));
    }

    // Scenario: LDAP-001/S-48 보고가 없으면 같은 문서를 3번 다시 쓴 뒤 출처별로 처리한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-48")]
    [InlineData(true, ApplyOrigin.PortalDeploy, 9, "", 0, null)]
    [InlineData(true, ApplyOrigin.PortalDeploy, 10, "B9", 0, TrackerRig.Waiting)]
    [InlineData(true, ApplyOrigin.PortalDeploy, 39, "B9 B10 B11", 0, TrackerRig.Waiting)]
    [InlineData(true, ApplyOrigin.PortalDeploy, 40, "B9 B10 B11 A12", 1, TrackerRig.NoResponse)]
    [InlineData(true, ApplyOrigin.OperatorEdit, 40, "B9 B10 B11 A12", 0, TrackerRig.NoResponse)]
    [InlineData(false, ApplyOrigin.Startup, 40, "B9 B10 B11", 0, TrackerRig.NoResponse)]
    public void CheckTimeout_ByElapsedTime_RewritesThenHandlesFileAndMemoryBySource(
        bool lastIsA, ApplyOrigin source, int elapsedSeconds, string written, int restoreCalls, string? warning)
    {
        var rig = RigWithPendingB(lastIsA, source);
        var writesBefore = rig.Effects.Writes.Count;

        var decided = rig.Run(elapsedSeconds);

        Assert.Equal(written, rig.Written(writesBefore));
        Assert.Equal(elapsedSeconds == 40 ? [ApplyResult.TimedOut] : Array.Empty<ApplyResult>(), decided.Select(outcome => outcome.Result));
        Assert.Equal(restoreCalls, rig.Effects.RestoreCalls);
        Assert.Equal(warning, rig.Warning);
        Assert.Null(rig.Reason);
    }

    // Scenario: LDAP-001/S-50 포털 배포인데 .bak이 없으면 파일을 두고 그 사실을 알린다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-50")]
    public void HandleReport_PortalRejectionWithoutBackup_ReportsFileNotRestoredAndRewritesMemory()
    {
        var rig = RigWithPendingB(lastIsA: true, ApplyOrigin.PortalDeploy);
        rig.Effects.BackupBytes = null;

        var outcome = rig.Reject(Documents.B, 8);

        Assert.Contains("파일을 되돌리지 못함", outcome.Notes);
        Assert.Equal((Documents.A, 9UL), rig.Effects.Writes[^1]);
    }

    // Scenario: LDAP-001/S-51 되돌릴 마지막 적용 문서가 없으면 공유 메모리를 그대로 둔다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-51")]
    public void HandleReport_RejectedWithoutLastApplied_LeavesMemoryAndKeepsRejectionReason()
    {
        var rig = RigWithPendingB(lastIsA: false, ApplyOrigin.OperatorEdit);

        var outcome = rig.Reject(Documents.B, 8, "bad");

        Assert.Single(rig.Effects.Writes);
        Assert.Contains("공유 메모리를 되돌리지 못함", outcome.Notes);
        Assert.Equal(TrackerRig.RejectedText(8, Documents.B, "bad"), rig.Reason);
    }

    // Scenario: LDAP-001/S-53 응답 없음 뒤 늦은 config_updated는 성공이 아니다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-53")]
    [InlineData(8)]
    [InlineData(11)]
    public void HandleReport_LateConfirmationAfterNoResponse_RewritesRolledBackDocumentOnce(int lateSequence)
    {
        var rig = RigWithPendingB(lastIsA: true, ApplyOrigin.OperatorEdit);
        rig.Run(40);
        var writes = rig.Effects.Writes.Count;

        rig.Confirm(Documents.B, (ulong)lateSequence);

        Assert.Equal(Documents.A, rig.Tracker.LastApplied);
        // 성공한 쓰기는 A7, B8, 다시 쓴 B9~B11, 되돌린 A12, 늦은 보고에 다시 쓴 A13의 7건이다.
        Assert.Equal(7, rig.Effects.Writes.Count);
        Assert.Equal("A13", rig.Written(writes));
        Assert.Equal(ApplyOrigin.Rollback, rig.Tracker.Pending!.Origin);
        Assert.Equal(TrackerRig.NoResponse, rig.Warning);
        Assert.Null(rig.Reason);
    }

    // Scenario: LDAP-001/S-54 되돌린 문서가 적용되지 않아도 더 되돌리지 않는다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-54")]
    [InlineData("timeout", "A10 A11 A12")]
    [InlineData("rejected", "")]
    public void RolledBackDocumentNotApplied_DoesNotRollBackFurther(string trigger, string written)
    {
        var rig = RigWithPendingB(lastIsA: true, ApplyOrigin.OperatorEdit);
        rig.Reject(Documents.B, 8);
        var writes = rig.Effects.Writes.Count;
        var restores = rig.Effects.RestoreCalls;

        if (trigger == "timeout")
        {
            rig.Run(40);
        }
        else
        {
            rig.Reject(Documents.A, 9);
        }

        Assert.Equal(written, rig.Written(writes));
        Assert.Equal(restores, rig.Effects.RestoreCalls);
        Assert.Equal(TrackerRig.RejectedText(8, Documents.B, "bad"), rig.Reason);
    }

    // Scenario: LDAP-001/S-98 운영자의 새 문서가 대기 중이면 실패한 일련번호의 늦은 보고를 무시한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-98")]
    [InlineData(8)]
    [InlineData(11)]
    public void HandleReport_LateReportOfFailedSequenceWhileNewDocumentPending_IsIgnored(int lateSequence)
    {
        var rig = RigWithPendingB(lastIsA: true, ApplyOrigin.OperatorEdit);
        rig.Run(40);
        rig.Tracker.Publish(Documents.C, ApplyOrigin.OperatorEdit);
        var writes = rig.Effects.Writes.Count;
        var warningBefore = rig.Warning;

        rig.Confirm(Documents.B, (ulong)lateSequence);

        Assert.Equal(writes, rig.Effects.Writes.Count);
        Assert.Equal(Documents.C, rig.Tracker.Pending!.Document);
        Assert.Equal(13UL, rig.Tracker.Pending.Sequence);
        Assert.Equal(Documents.A, rig.Tracker.LastApplied);
        Assert.Equal(warningBefore, rig.Warning);
    }

    private const string OwnerError = "객체 소유자가 허용되지 않습니다 (Global\\PurplexLdapRules)";

    // Scenario: LDAP-001/S-94 공유 메모리에 쓰지 못하면 상태 사유가 켜지고 다음 새 문서가 확인되면 사라진다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-94")]
    public void Publish_WriteFails_TurnsOnReasonWithWriteErrorText()
    {
        var rig = new TrackerRig(firstSequence: 8);
        rig.Effects.WriteError = OwnerError;

        var result = rig.Tracker.Publish(Documents.B, ApplyOrigin.OperatorEdit);

        Assert.False(result.Succeeded);
        Assert.Equal(TrackerRig.RejectionPrefix + OwnerError, rig.Reason);
    }

    // Scenario: LDAP-001/S-94 공유 메모리에 쓰지 못하면 상태 사유가 켜지고 다음 새 문서가 확인되면 사라진다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-94")]
    [InlineData(ApplyOrigin.OperatorEdit, false)]
    [InlineData(ApplyOrigin.Rollback, true)]
    public void Publish_AfterRecovery_ConfirmedNewDocumentClearsReasonButRollbackDoesNot(ApplyOrigin recoveredOrigin, bool reasonStays)
    {
        var rig = new TrackerRig(firstSequence: 8);
        rig.Effects.WriteError = OwnerError;
        rig.Tracker.Publish(Documents.B, ApplyOrigin.OperatorEdit);
        rig.Effects.WriteError = null;

        var written = rig.Tracker.Publish(Documents.C, recoveredOrigin);
        rig.Confirm(Documents.C, written.Sequence);

        Assert.Equal(reasonStays, rig.Reason is not null);
        if (reasonStays)
        {
            Assert.Equal(TrackerRig.RejectionPrefix + OwnerError, rig.Reason);
        }
    }

    // Scenario: LDAP-001/S-94 공유 메모리에 쓰지 못하면 상태 사유가 켜지고 다음 새 문서가 확인되면 사라진다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-94")]
    public void Publish_RollbackWriteFailsWhileMismatchReasonExists_KeepsTheMismatchReason()
    {
        var rig = new TrackerRig(firstSequence: 7);
        var mismatch = TrackerRig.RejectionPrefix + "해시 불일치 (일련번호 7)";
        rig.Reasons.Set(StatusReasonSlot.RulesNotApplied, mismatch);
        rig.Effects.WriteError = OwnerError;

        rig.Tracker.Publish(Documents.A, ApplyOrigin.Rollback);

        Assert.Equal(mismatch, rig.Reason);
    }

    // Scenario: LDAP-001/S-94 공유 메모리에 쓰지 못하면 상태 사유가 켜지고 다음 새 문서가 확인되면 사라진다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-94")]
    public void HandleReport_PendingDocumentConfirmedAfterLaterWriteFailed_KeepsReasonUntilNextNewDocumentIsConfirmed()
    {
        var rig = new TrackerRig(firstSequence: 7);
        rig.Tracker.Publish(Documents.A, ApplyOrigin.OperatorEdit);
        rig.Effects.WriteError = OwnerError;
        rig.Tracker.Publish(Documents.B, ApplyOrigin.OperatorEdit);

        rig.Confirm(Documents.A, 7);
        var reasonAfterOldConfirmation = rig.Reason;
        rig.Effects.WriteError = null;
        var recovered = rig.Tracker.Publish(Documents.C, ApplyOrigin.OperatorEdit);
        rig.Confirm(Documents.C, recovered.Sequence);

        Assert.Equal(TrackerRig.RejectionPrefix + OwnerError, reasonAfterOldConfirmation);
        Assert.Null(rig.Reason);
    }

    // Scenario: LDAP-001/S-99 일련번호를 공개한 뒤 알림만 실패하면 쓰기는 성공이고 경고를 돌려준다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-99")]
    public void Publish_WriteResultCarriesWarning_LogsTheWarningText()
    {
        var rig = new TrackerRig(firstSequence: 7);
        rig.Effects.WriteWarning = "변경 알림을 켜지 못했습니다 (오류 6)";

        var result = rig.Tracker.Publish(Documents.A, ApplyOrigin.OperatorEdit);

        Assert.True(result.Succeeded);
        Assert.Contains(rig.Log.Warnings, line => line.Contains("변경 알림을 켜지 못했습니다 (오류 6)", StringComparison.Ordinal));
    }
}
