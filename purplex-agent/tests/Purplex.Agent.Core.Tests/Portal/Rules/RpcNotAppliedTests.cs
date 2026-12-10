using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>
/// RPC 프로세스마다의 미적용 항목(PORTAL-004 BR-36~BR-41). 재료는 실제 적용 추적기, 시도 기록, 조사 결과다.
/// 계약: <c>RpcNotAppliedItems.Build(RpcNotAppliedFacts { Apply = tracker.Snapshot, Probe, Attempts = ledger.Snapshot, ChannelNotReadySince })</c>,
/// <c>RpcAttemptLedger.Record(RpcAttemptEnd(RpcProcess, long CreationTime, DateTimeOffset EndedAt) { Result, ExceptionType })</c>.
/// </summary>
public sealed class RpcNotAppliedTests
{
    private static readonly RpcProcess Svc = new("svc.exe", 900);
    private static readonly RpcPublishedDocument Document = new(9, "0123456789abcdef", 2);

    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _log = new();
    private readonly RpcAttemptLedger _ledger = new();
    private readonly RpcApplyTracker _tracker;

    public RpcNotAppliedTests()
    {
        _tracker = new RpcApplyTracker(new RpcApplyTrackerOptions
        {
            Reasons = new StatusReasons(_log),
            Log = _log,
            Clock = _clock,
            Attempts = _ledger,
        });
    }

    private ProbeSnapshot Scan(params ClassifiedProcess[] processes) => new(ScanResult.Success(processes), _clock.GetUtcNow());

    private static ClassifiedProcess Found(ProcessClass kind, RpcProcess process) => new(kind, process) { CreationTime = 1 };

    private void Attempted(RpcProcess process, int times, AttemptResult result)
    {
        for (var number = 0; number < times; number++)
        {
            _ledger.Record(new RpcAttemptEnd(process, 1, _clock.GetUtcNow()) { Result = result });
        }
    }

    private IReadOnlyList<NotInjectedItem> Build(ProbeSnapshot? probe, DateTimeOffset? channelNotReadySince = null) =>
        RpcNotAppliedItems.Build(new RpcNotAppliedFacts
        {
            Apply = _tracker.Snapshot,
            Probe = probe,
            Attempts = _ledger.Snapshot,
            ChannelNotReadySince = channelNotReadySince,
        });

    // Scenario: PORTAL-004/S-28 RPC 상황마다 이유와 시도 수와 글자가 정해진다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-28")]
    [InlineData(ProcessClass.Missing, "시도 기록 없음", "waiting", 0, "주입을 기다립니다")]
    [InlineData(ProcessClass.Missing, "1번 실패", "waiting", 1, "주입을 다시 시도합니다 (단계 스레드 만들기, 오류 5)")]
    [InlineData(ProcessClass.Missing, "3번 실패", "fail", 3, "주입 실패 (단계 스레드 만들기, 오류 5)")]
    [InlineData(ProcessClass.Missing, "30초 초과", "time_over", 1, "원격 로드 시간 초과 (30초)")]
    [InlineData(ProcessClass.Missing, "예외", "fail", 1, "주입 중 예외 (IOException)")]
    [InlineData(ProcessClass.Injected, "거부", "rejected", 1, "DLL이 거부함 (일련번호 9, 해시 0123456789abcdef): bad")]
    [InlineData(ProcessClass.Injected, "불일치", "fail", 1, "해시 불일치 (일련번호 9)")]
    [InlineData(ProcessClass.Injected, "적용 보고 없음", "no_response", 1, "적용 보고 없음 (일련번호 9)")]
    [InlineData(ProcessClass.Injected, "아직 보고 없음", "waiting", 1, "적용 보고를 기다립니다 (일련번호 9)")]
    public void Build_ProcessSituation_HasReasonAttemptsAndDetail(
        ProcessClass kind, string situation, string reason, int attempts, string detail)
    {
        _tracker.DocumentWritten(Document);
        Arrange(situation);

        var item = Assert.Single(Build(Scan(Found(kind, Svc))));

        Assert.Equal(("rpc", (long?)900, "svc.exe"), (item.Protection, item.ProcessId, item.ProcessName));
        Assert.Equal((reason, attempts, detail), (item.Reason, item.Attempts, item.Detail));
    }

    // Scenario: PORTAL-004/S-28 RPC 상황마다 이유와 시도 수와 글자가 정해진다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-28")]
    [InlineData(ProcessClass.Injected, "적용함")]
    [InlineData(ProcessClass.Protected, "시도 기록 없음")]
    [InlineData(ProcessClass.Wow64, "시도 기록 없음")]
    [InlineData(ProcessClass.Unreadable, "시도 기록 없음")]
    public void Build_AppliedOrUninjectableProcess_HasNoItem(ProcessClass kind, string situation)
    {
        _tracker.DocumentWritten(Document);
        Arrange(situation);

        var items = Build(Scan(Found(kind, Svc)));

        Assert.Empty(items);
    }

    // Scenario: PORTAL-004/S-28 RPC 상황마다 이유와 시도 수와 글자가 정해진다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-28")]
    public void Build_FailedAttempt_DatesTheItemWhenTheLastAttemptEnded()
    {
        _tracker.DocumentWritten(Document);
        _clock.Advance(TimeSpan.FromSeconds(1));
        var ended = _clock.GetUtcNow();
        Attempted(Svc, 3, AttemptResult.Failure(AttemptSteps.CreateThread, 5));
        _clock.Advance(TimeSpan.FromSeconds(1));

        var item = Assert.Single(Build(Scan(Found(ProcessClass.Missing, Svc))));

        Assert.Equal(ended, item.OccurredAt);
    }

    // Scenario: PORTAL-004/S-29 통로가 준비되지 않았거나 LSASS를 건너뛰면 그 항목을 만든다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-29")]
    public void Build_ChannelNotReady_HasOneItemWithoutProcess()
    {
        var since = _clock.GetUtcNow();

        var item = Assert.Single(Build(probe: null, channelNotReadySince: since));

        Assert.Equal(("rpc", (long?)null, (string?)null), (item.Protection, item.ProcessId, item.ProcessName));
        Assert.Equal(("waiting", 0, "규칙 통로가 준비되지 않았습니다", since), (item.Reason, item.Attempts, item.Detail, item.OccurredAt));
    }

    // Scenario: PORTAL-004/S-29 통로가 준비되지 않았거나 LSASS를 건너뛰면 그 항목을 만든다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-29")]
    public async Task Build_LsassSkippedByCrashMarker_HasSkippedItem()
    {
        var services = new PathServices(_clock, _log, new StatusReasons(_log));
        using var coordinator = new LsassInjectionCoordinator(new CrashMarkerKeeper(FakeCrashMarkerFile.WithValue(3), services), ["rpc"]);
        await using var rig = new RpcJobRig(coordinator);
        rig.Processes.Add(712, "lsass.exe", ProbeSamples.Missing() with { ImagePath = @"C:\Windows\System32\lsass.exe" });
        rig.Tracker.DocumentWritten(Document);
        rig.Start();
        RpcJobRig.Until(() => rig.Log.Warnings.Any(line => line.StartsWith("RPC 중요 프로세스 주입을 건너뜁니다: ", StringComparison.Ordinal)));

        var items = RpcNotAppliedItems.Build(new RpcNotAppliedFacts
        {
            Apply = rig.Tracker.Snapshot,
            Probe = Scan(Found(ProcessClass.Missing, new RpcProcess("lsass.exe", 712))),
            Attempts = rig.Ledger.Snapshot,
        });

        var item = Assert.Single(items);
        Assert.Equal(((long?)712, "lsass.exe"), (item.ProcessId, item.ProcessName));
        Assert.Equal(("skipped", 0, "크래시 반복 방지 표시 때문에 LSASS를 건너뛰었습니다"), (item.Reason, item.Attempts, item.Detail));
        Assert.Empty(rig.Attempt.Requests);
    }

    // Scenario: PORTAL-004/S-30 조사 캐시가 없으면 스스로 보고한 프로세스와 시도 기록의 실패를 담는다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-30")]
    [InlineData("꺼짐(주기 0)")]
    [InlineData("아직 첫 조사 전")]
    [InlineData("마지막 조사 실패")]
    public void Build_WithoutProbeResult_HasSelfReportedAndRecordedFailures(string probeState)
    {
        _tracker.DocumentWritten(Document);
        _tracker.HandleReport(RpcEvents.Rejected(Svc, Document, "bad"));
        Attempted(new RpcProcess("spoolsv.exe", 1234), 3, AttemptResult.Failure(AttemptSteps.OpenTarget, 5));

        var items = RpcNotAppliedItems.Build(new RpcNotAppliedFacts
        {
            Apply = _tracker.Snapshot,
            ProbeOff = probeState == "꺼짐(주기 0)",
            Probe = probeState == "마지막 조사 실패" ? new ProbeSnapshot(ScanResult.Failure("x"), _clock.GetUtcNow()) : null,
            Attempts = _ledger.Snapshot,
        });

        Assert.Equal(
            [((long?)900, "rejected", 1), (1234, "fail", 3)],
            items.Select(item => (item.ProcessId, item.Reason, item.Attempts)));
    }

    // Scenario: PORTAL-004/S-31 보호·32비트·모름 프로세스가 있어도 나머지가 적용하면 ruleUpdated는 참이다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-31")]
    public void Pulled_OnlyUninjectableProcessesRemain_IsUpdatedWithNoItems()
    {
        RpcProcess[] injected = [new("lsass.exe", 712), new("spoolsv.exe", 2048)];
        _tracker.DocumentWritten(Document);
        foreach (var process in injected)
        {
            _tracker.HandleReport(RpcEvents.Updated(process, Document));
        }

        var probe = Scan(
            Found(ProcessClass.Injected, injected[0]),
            Found(ProcessClass.Injected, injected[1]),
            Found(ProcessClass.Protected, new RpcProcess("csrss.exe", 600)),
            Found(ProcessClass.Wow64, new RpcProcess("app32.exe", 3000)),
            Found(ProcessClass.Unreadable, new RpcProcess("Registry", 100)));
        var condition = RpcRuleUpdated.Judge(new RpcDllState(
            Document.Hash, _tracker.Current?.Hash, _tracker.Applied, _tracker.Rejected, _tracker.Mismatched));
        var file = PortalSamples.Utf8("""{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[]}""");

        var response = RuleResponses.Pulled(new RulePullInput(file, _clock.GetUtcNow(), null, condition) { NotInjected = Build(probe) });

        Assert.EndsWith("\"ruleUpdated\":true,\"message\":\"\",\"notInjectedReason\":[]}", response.Payload, StringComparison.Ordinal);
    }

    private void Arrange(string situation)
    {
        switch (situation)
        {
            case "1번 실패":
                Attempted(Svc, 1, AttemptResult.Failure(AttemptSteps.CreateThread, 5));
                break;
            case "3번 실패":
                Attempted(Svc, 3, AttemptResult.Failure(AttemptSteps.CreateThread, 5));
                break;
            case "30초 초과":
                Attempted(Svc, 1, AttemptResult.Failure(AttemptSteps.WaitThread, 258));
                break;
            case "예외":
                _ledger.Record(new RpcAttemptEnd(Svc, 1, _clock.GetUtcNow()) { ExceptionType = "IOException" });
                break;
            case "거부":
                _tracker.HandleReport(RpcEvents.Rejected(Svc, Document, "bad"));
                break;
            case "불일치":
                _tracker.HandleReport(RpcEvents.Updated(Svc, Document with { Hash = "ffffffffffffffff" }));
                break;
            case "적용 보고 없음":
                _tracker.UpdateMissing([Svc]);
                break;
            case "적용함":
                _tracker.HandleReport(RpcEvents.Updated(Svc, Document));
                break;
        }
    }
}
