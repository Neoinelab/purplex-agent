using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Applying;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>
/// LSASS의 상황이 미적용 항목 하나가 된다(PORTAL-004 BR-26~BR-28). 상황은 실제 주입 경로와 실제 적용 추적기로 만든다.
/// 계약(Core.Portal.Rules): <c>LsassNotAppliedItems.Build(LsassInjectionSnapshot injection, LdapApplySnapshot apply)</c>.
/// </summary>
public sealed class LsassNotAppliedTests
{
    private static NotInjectedItem Single(IReadOnlyList<NotInjectedItem> items)
    {
        var item = Assert.Single(items);
        Assert.Equal(("ldap", "lsass.exe"), (item.Protection, item.ProcessName));
        return item;
    }

    // Scenario: PORTAL-004/S-22 LDAP 상황마다 이유와 시도 수와 글자가 정해진다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-22")]
    [InlineData("실행 계정이 SYSTEM이 아님", "skipped", 0, "실행 계정이 SYSTEM이 아닙니다")]
    [InlineData("함수 위치를 구하지 못함", "skipped", 0, "함수 위치를 구하지 못했습니다")]
    [InlineData("LSASS가 RunAsPPL", "skipped", 0, "LSASS가 보호 프로세스라 주입을 건너뛰었습니다 (RunAsPPL 확인 필요)")]
    [InlineData("주입 두 번째 시도 중", "waiting", 2, "LSASS에 DLL을 주입하는 중입니다")]
    [InlineData("주입 3번 실패", "fail", 3, "주입 실패 (단계 대상 열기, 오류 5, RunAsPPL 확인 필요)")]
    [InlineData("protection_added 30초 초과", "time_over", 1, "protection_added 시간 초과 (30초)")]
    public void Build_InjectionSituation_HasReasonAttemptsAndDetail(string situation, string reason, int attempts, string detail)
    {
        var injection = LsassSituations.Create(situation);

        var item = Single(LsassNotAppliedItems.Build(injection, new TrackerRig(1).Tracker.Snapshot));

        Assert.Equal((reason, attempts, detail), (item.Reason, item.Attempts, item.Detail));
    }

    // Scenario: PORTAL-004/S-22 LDAP 상황마다 이유와 시도 수와 글자가 정해진다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-22")]
    [InlineData("다시 씀, 연결됨", "waiting", 2, "LDAP DLL의 적용 보고를 기다립니다 (일련번호 9)")]
    [InlineData("연결 없음", "waiting", 1, "LDAP DLL의 이벤트 파이프 연결을 기다립니다 (일련번호 8)")]
    [InlineData("응답 없음", "no_response", 4, "LDAP DLL이 같은 규칙을 4번 써도 응답하지 않았습니다 (일련번호 8~11, 해시 d00000000000000B)")]
    [InlineData("거부", "rejected", 1, "LDAP DLL이 규칙을 거부했습니다 (일련번호 8, 해시 d00000000000000B): bad")]
    [InlineData("불일치", "fail", 1, "LDAP DLL이 보고한 해시가 에이전트와 다릅니다 (일련번호 8)")]
    public void Build_ApplySituation_HasReasonAttemptsAndDetail(string situation, string reason, int attempts, string detail)
    {
        var rig = new TrackerRig(firstSequence: 8, connected: situation != "연결 없음");
        rig.Tracker.Publish(Documents.B, ApplyOrigin.PortalDeploy);
        switch (situation)
        {
            case "다시 씀, 연결됨":
                rig.Run(10);
                break;
            case "응답 없음":
                rig.Run(40);
                break;
            case "거부":
                rig.Reject(Documents.B, 8, "bad");
                break;
            case "불일치":
                rig.Tracker.HandleReport(LdapEvents.ConfigUpdated(8, Documents.B.DocumentHash, "other", Documents.B.RuleCount));
                break;
        }

        var item = Single(LsassNotAppliedItems.Build(new LsassInjectionJournal(rig.Clock).Latest, rig.Tracker.Snapshot));

        Assert.Equal((reason, attempts, detail), (item.Reason, item.Attempts, item.Detail));
    }

    // Scenario: PORTAL-004/S-22 LDAP 상황마다 이유와 시도 수와 글자가 정해진다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-22")]
    [InlineData(25, 0)]
    [InlineData(40, 40)]
    public void Build_UpdateInProgressOrDecided_DatesItFromFirstWriteOrDecision(int elapsed, int occurredAfter)
    {
        var rig = new TrackerRig(firstSequence: 8);
        var start = rig.Clock.GetUtcNow();
        rig.Tracker.Publish(Documents.B, ApplyOrigin.PortalDeploy);
        rig.Run(elapsed);

        var item = Single(LsassNotAppliedItems.Build(new LsassInjectionJournal(rig.Clock).Latest, rig.Tracker.Snapshot));

        Assert.Equal(start.AddSeconds(occurredAfter), item.OccurredAt);
    }

    // Scenario: PORTAL-004/S-22 LDAP 상황마다 이유와 시도 수와 글자가 정해진다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-22")]
    public void Build_ProtectedAndConfirmed_HasNoItem()
    {
        var path = new PathRig(Fakes.FakeCrashMarkerFile.WithValue(null), new Fakes.FakeInjectionAttempt());
        var injected = path.Drive(path.NewPath.InjectAsync(path.Request, CancellationToken.None));
        path.Waiter.OnProtectionAdded();
        var rig = new TrackerRig(firstSequence: 8);
        rig.PublishAndConfirm(Documents.B);

        var items = LsassNotAppliedItems.Build(path.Journal.Latest, rig.Tracker.Snapshot);

        Assert.True(injected);
        Assert.Empty(items);
    }

    // Scenario: PORTAL-004/S-23 DLL이 LSASS에 없는 이유가 규칙 기록보다 먼저 보인다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-23")]
    public void Build_StoredRejectionAndInjectionFailure_ShowsOnlyTheInjectionFailure()
    {
        var rig = new TrackerRig(firstSequence: 1, connected: false, StoredRejection());

        var item = Single(LsassNotAppliedItems.Build(LsassSituations.Create("주입 3번 실패"), rig.Tracker.Snapshot));

        Assert.Equal(("fail", 3, 1234L), (item.Reason, item.Attempts, item.ProcessId!.Value));
    }

    // Scenario: PORTAL-004/S-23 DLL이 LSASS에 없는 이유가 규칙 기록보다 먼저 보인다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-23")]
    public void Build_StoredRejectionAlone_ShowsItWithTheRecordedProcessAndTime()
    {
        var stored = StoredRejection();
        var rig = new TrackerRig(firstSequence: 1, connected: false, stored);

        var item = Single(LsassNotAppliedItems.Build(new LsassInjectionJournal(rig.Clock).Latest, rig.Tracker.Snapshot));

        Assert.Equal(
            ("rejected", (long?)712, 1, stored.Detail, stored.OccurredAt),
            (item.Reason, item.ProcessId, item.Attempts, item.Detail, item.OccurredAt));
    }

    private static NotAppliedRecord StoredRejection() => new()
    {
        Reason = "rejected",
        ProcessId = 712,
        Attempts = 1,
        Detail = "LDAP DLL이 규칙을 거부했습니다 (일련번호 8, 해시 00c1a2b3d4e5f607): rule parse failed",
        OccurredAt = new DateTimeOffset(2026, 12, 8, 9, 0, 1, TimeSpan.Zero),
        Sequence = 8,
        DocumentHash = "00c1a2b3d4e5f607",
    };
}
