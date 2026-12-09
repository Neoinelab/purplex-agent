using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Applying;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>
/// 되돌림 문서를 기다리는 동안에도 새 규칙이 왜 적용되지 않았는지 보인다(PORTAL-004 BR-27의 되돌림 갱신 규칙).
/// 상황은 실제 적용 추적기로 만든다. 문서B를 8로 쓰고 다시 쓰기 9~11, 되돌림 12다(거부면 되돌림 9).
/// </summary>
public sealed class LsassRollbackItemTests
{
    private const string Rejected = "LDAP DLL이 규칙을 거부했습니다 (일련번호 8, 해시 d00000000000000B): bad";
    private const string NoResponse = "LDAP DLL이 같은 규칙을 4번 써도 응답하지 않았습니다 (일련번호 8~11, 해시 d00000000000000B)";

    // Scenario: PORTAL-004/S-52 되돌리는 동안에도 거부와 응답 없음 항목이 보인다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-52")]
    [InlineData("거부, 되돌림 대기", "rejected", 1, Rejected)]
    [InlineData("거부, 되돌림 중 끊김", "rejected", 1, Rejected)]
    [InlineData("운영자 편집 거부, 되돌림 대기", "rejected", 1, Rejected)]
    [InlineData("응답 없음, 되돌림 대기", "no_response", 4, NoResponse)]
    [InlineData("응답 없음, 되돌림 중 끊김", "no_response", 4, NoResponse)]
    [InlineData("응답 없음, 늦은 보고로 다시 쓴 되돌림 대기", "no_response", 4, NoResponse)]
    [InlineData("응답 없음, 되돌림도 응답 없음", "no_response", 4, NoResponse)]
    public void Build_FailureWhileRollbackUnconfirmed_ShowsTheFailureNotWaiting(string situation, string reason, int attempts, string detail)
    {
        var origin = situation.StartsWith("운영자", StringComparison.Ordinal) ? ApplyOrigin.OperatorEdit : ApplyOrigin.PortalDeploy;
        var rig = TrackerRig.WithPendingB(origin);
        if (situation.Contains("거부", StringComparison.Ordinal))
        {
            rig.Reject(Documents.B, 8, "bad");
        }
        else
        {
            rig.Run(40);
        }

        var failedAt = rig.Clock.GetUtcNow();
        Continue(rig, situation);

        var item = Assert.Single(LsassNotAppliedItems.Build(new LsassInjectionJournal(rig.Clock).Latest, rig.Tracker.Snapshot));

        Assert.Equal((reason, attempts, detail), (item.Reason, item.Attempts, item.Detail));
        Assert.Equal(failedAt, item.OccurredAt);
    }

    // Scenario: PORTAL-004/S-53 되돌림이 아닌 새 갱신이 진행 중이면 waiting 항목이다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-53")]
    [InlineData("거부 뒤 새 배포, 연결됨", "LDAP DLL의 적용 보고를 기다립니다 (일련번호 10)")]
    [InlineData("거부 뒤 새 운영자 편집, 연결 끊김", "LDAP DLL의 이벤트 파이프 연결을 기다립니다 (일련번호 10)")]
    [InlineData("저장한 거부 기록, 다시 시작한 뒤의 시작 문서", "LDAP DLL의 적용 보고를 기다립니다 (일련번호 8)")]
    public void Build_NewUpdateAfterAFailure_IsWaiting(string situation, string detail)
    {
        var rig = AfterFailureWithNewUpdate(situation);

        var item = Assert.Single(LsassNotAppliedItems.Build(new LsassInjectionJournal(rig.Clock).Latest, rig.Tracker.Snapshot));

        Assert.Equal(("waiting", 1, detail), (item.Reason, item.Attempts, item.Detail));
    }

    // 실패가 정해진 뒤의 일을 이어 간다. 마지막 줄만 되돌림 갱신까지 끝나고, 나머지는 되돌림 갱신이 남아 있다.
    private static void Continue(TrackerRig rig, string situation)
    {
        rig.Clock.Advance(TimeSpan.FromSeconds(1));
        if (situation.EndsWith("끊김", StringComparison.Ordinal))
        {
            rig.Tracker.SetConnected(false);
        }
        else if (situation.Contains("늦은 보고", StringComparison.Ordinal))
        {
            rig.Confirm(Documents.B, 8);
        }
        else if (situation.EndsWith("되돌림도 응답 없음", StringComparison.Ordinal))
        {
            rig.Run(40);
            Assert.Null(rig.Tracker.Pending);
            return;
        }

        Assert.Equal(ApplyOrigin.Rollback, rig.Tracker.Pending!.Origin);
    }

    private static TrackerRig AfterFailureWithNewUpdate(string situation)
    {
        if (situation.StartsWith("저장한", StringComparison.Ordinal))
        {
            var restarted = new TrackerRig(firstSequence: 8, connected: true, new NotAppliedRecord
            {
                Reason = "rejected",
                ProcessId = 712,
                Attempts = 1,
                Detail = Rejected,
                OccurredAt = new DateTimeOffset(2026, 12, 8, 9, 0, 1, TimeSpan.Zero),
                Sequence = 8,
                DocumentHash = Documents.B.DocumentHash,
            });
            restarted.Tracker.Publish(Documents.A, ApplyOrigin.Startup);
            return restarted;
        }

        var rig = TrackerRig.WithPendingB();
        rig.Reject(Documents.B, 8, "bad");
        var disconnected = situation.EndsWith("끊김", StringComparison.Ordinal);
        if (disconnected)
        {
            rig.Tracker.SetConnected(false);
        }

        rig.Tracker.Publish(Documents.C, disconnected ? ApplyOrigin.OperatorEdit : ApplyOrigin.PortalDeploy);
        return rig;
    }
}
