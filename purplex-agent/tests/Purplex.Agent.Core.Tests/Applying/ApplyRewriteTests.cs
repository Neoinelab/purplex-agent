using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>
/// 응답 없는 LDAP DLL에 같은 문서를 다시 쓰고 어느 일련번호의 보고든 받는다(PORTAL-004 BR-1~BR-5).
/// 문서B를 8로 쓰고 다시 쓰기가 9·10·11, 되돌림이 12다.
/// </summary>
public sealed class ApplyRewriteTests
{
    // Scenario: PORTAL-004/S-01 보고가 없으면 10초마다 같은 문서를 새 일련번호로 다시 쓰고 40초에 출처별로 처리한다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-01")]
    [InlineData(ApplyOrigin.PortalDeploy, 9, "", 0, null)]
    [InlineData(ApplyOrigin.PortalDeploy, 10, "B9", 0, TrackerRig.Waiting)]
    [InlineData(ApplyOrigin.PortalDeploy, 39, "B9 B10 B11", 0, TrackerRig.Waiting)]
    [InlineData(ApplyOrigin.PortalDeploy, 40, "B9 B10 B11 A12", 1, TrackerRig.NoResponse)]
    [InlineData(ApplyOrigin.OperatorEdit, 40, "B9 B10 B11 A12", 0, TrackerRig.NoResponse)]
    [InlineData(ApplyOrigin.Startup, 40, "B9 B10 B11", 0, TrackerRig.NoResponse)]
    public void CheckTimeout_NoReport_RewritesEveryTenSecondsAndHandlesBySourceAtForty(
        ApplyOrigin source, int elapsed, string written, int restores, string? warning)
    {
        var rig = TrackerRig.WithPendingB(source);
        var before = rig.Effects.Writes.Count;

        rig.Run(elapsed);

        Assert.Equal(written, rig.Written(before));
        Assert.Equal(restores, rig.Effects.RestoreCalls);
        Assert.Equal(warning, rig.Warning);
        Assert.Null(rig.Reason);
    }

    // Scenario: PORTAL-004/S-01 보고가 없으면 10초마다 같은 문서를 새 일련번호로 다시 쓰고 40초에 출처별로 처리한다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-01")]
    [InlineData(ApplyOrigin.PortalDeploy, true)]
    [InlineData(ApplyOrigin.OperatorEdit, true)]
    [InlineData(ApplyOrigin.Startup, false)]
    public void CheckTimeout_NoResponse_SavesRecordOnlyWhenRolledBack(ApplyOrigin source, bool saved)
    {
        var rig = TrackerRig.WithPendingB(source);

        rig.Run(40);

        var expected = new NotAppliedRecord
        {
            Reason = "no_response",
            ProcessId = null,
            Attempts = 4,
            Detail = $"LDAP DLL이 같은 규칙을 4번 써도 응답하지 않았습니다 (일련번호 8~11, 해시 {Documents.B.DocumentHash})",
            OccurredAt = rig.Clock.GetUtcNow(),
            Sequence = 11,
            DocumentHash = Documents.B.DocumentHash,
        };
        Assert.Equal(saved ? expected : null, rig.Store.Stored);
        Assert.Equal(expected, rig.Tracker.Snapshot.LastFailure);
    }

    // Scenario: PORTAL-004/S-03 갱신이 쓴 어느 일련번호의 일치하는 보고든 확인이고 경고를 끈다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-03")]
    [InlineData(8)]
    [InlineData(10)]
    public void HandleReport_MatchingReportOfAnyWrittenSequence_ConfirmsAndStopsRewriting(int sequence)
    {
        var rig = TrackerRig.WithPendingB();
        rig.Run(25);
        var recorded = rig.Effects.Recorded.Count;

        var outcome = rig.Confirm(Documents.B, (ulong)sequence);

        Assert.Equal(ApplyResult.Confirmed, outcome.Result);
        Assert.Equal(Documents.B, rig.Tracker.LastApplied);
        Assert.Equal((ulong)sequence, Assert.Single(rig.Effects.Recorded.Skip(recorded)).Sequence);
        Assert.Null(rig.Warning);
        var writes = rig.Effects.Writes.Count;
        rig.Run(15);
        Assert.Equal(writes, rig.Effects.Writes.Count);
    }

    // Scenario: PORTAL-004/S-04 다시 쓰기 중의 거부와 불일치는 지금처럼 처리하고 경고를 끈다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-04")]
    public void HandleReport_RejectionOfARewrite_TurnsOffWarningAndRollsBack()
    {
        var rig = TrackerRig.WithPendingB();
        rig.Run(15);
        Assert.Equal(TrackerRig.Waiting, rig.Warning);

        var outcome = rig.Reject(Documents.B, 9, "bad");

        Assert.Equal(ApplyResult.Rejected, outcome.Result);
        Assert.Null(rig.Warning);
        Assert.Equal(TrackerRig.RejectedText(9, Documents.B, "bad"), rig.Reason);
        Assert.Equal(1, rig.Effects.RestoreCalls);
        Assert.Equal(Documents.A, rig.Effects.Writes[^1].Document);
    }

    // Scenario: PORTAL-004/S-04 다시 쓰기 중의 거부와 불일치는 지금처럼 처리하고 경고를 끈다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-04")]
    public void HandleReport_MismatchOfAnEarlierSequence_TurnsOffWarningWithoutRollback()
    {
        var rig = TrackerRig.WithPendingB();
        rig.Run(15);
        var writes = rig.Effects.Writes.Count;

        var outcome = rig.Tracker.HandleReport(LdapEvents.ConfigUpdated(8, Documents.B.DocumentHash, "other", Documents.B.RuleCount));

        Assert.Equal(ApplyResult.Mismatch, outcome.Result);
        Assert.Null(rig.Warning);
        Assert.Equal(TrackerRig.RejectionPrefix + "해시 불일치 (일련번호 8)", rig.Reason);
        Assert.Equal(0, rig.Effects.RestoreCalls);
        Assert.Equal(writes, rig.Effects.Writes.Count);
    }

    // Scenario: PORTAL-004/S-45 결과가 정해진 뒤 온 같은 갱신의 보고와 다른 문서의 보고는 결과가 아니다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-45")]
    [InlineData("updated 8", "updated 9")]
    [InlineData("updated 8", "rejected 9")]
    [InlineData("rejected 9", "rejected 8")]
    [InlineData("none", "rejected 9 other")]
    public void HandleReport_AfterDecisionOrForAnotherDocument_ChangesNothing(string first, string second)
    {
        var rig = TrackerRig.WithPendingB();
        rig.Run(10);
        // 일련번호 9의 다시 쓰기가 있어야 아래의 보고가 "같은 갱신의 보고"다.
        Assert.Equal((Documents.B, 9UL), (rig.Tracker.Pending!.Document, rig.Tracker.Pending.Sequence));
        Send(rig, first);
        var before = State(rig);

        Send(rig, second);

        Assert.Equal(before, State(rig));
    }

    private static void Send(TrackerRig rig, string report)
    {
        var parts = report.Split(' ');
        if (parts[0] == "updated")
        {
            rig.Confirm(Documents.B, ulong.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
        }
        else if (parts[0] == "rejected")
        {
            var document = parts.Length > 2 ? Documents.C : Documents.B;
            rig.Reject(document, ulong.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    // 적용 이력 수, 두 상태 사유, 공유 메모리 쓰기, 대기 중인 갱신의 마지막 일련번호.
    private static (int, string?, string?, string, ulong?) State(TrackerRig rig) =>
        (rig.Effects.Recorded.Count, rig.Reason, rig.Warning, rig.Written(0), rig.Tracker.Pending?.Sequence);
}
