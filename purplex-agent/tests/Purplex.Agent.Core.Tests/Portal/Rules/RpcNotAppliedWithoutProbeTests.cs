using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>
/// 조사 캐시가 없어도 에이전트가 이미 아는 RPC 실패는 숨기지 않는다(PORTAL-004 BR-39).
/// 계약: <c>RpcNotAppliedFacts.ProbeOff</c>(<c>bool</c>, 조사를 끈 설정이면 참). 거짓이고 <c>Probe</c>가 없거나 실패면 첫 조사 전·마지막 조사 실패다.
/// </summary>
public sealed class RpcNotAppliedWithoutProbeTests
{
    private const string CreateThread = "단계 스레드 만들기, 오류 5";
    private const string Failed = "주입 실패 (" + CreateThread + ")";
    private const string Retrying = "주입을 다시 시도합니다 (" + CreateThread + ")";
    private const string HookReason = "후킹을 시작하지 못했습니다";
    private const string Released = "DLL이 보호를 해제했습니다 (" + HookReason + ")";
    private const string TimeoutReason = "첫 RPC 규칙 문서 대기 시간 초과 (25초)";

    private static readonly RpcProcess Spool = new("spoolsv.exe", 1234);
    private static readonly RpcProcess Other = new("svc.exe", 900);
    private static readonly RpcPublishedDocument Document = new(9, "0123456789abcdef", 2);

    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _log = new();
    private readonly RpcAttemptLedger _ledger = new();
    private readonly RpcApplyTracker _tracker;

    public RpcNotAppliedWithoutProbeTests()
    {
        _tracker = new RpcApplyTracker(new RpcApplyTrackerOptions
        {
            Reasons = new StatusReasons(_log),
            Log = _log,
            Clock = _clock,
            Attempts = _ledger,
        });
        _tracker.DocumentWritten(Document);
    }

    // Scenario: PORTAL-004/S-54 조사 캐시가 없어도 아는 실패와 스스로 빠진 DLL은 항목이 된다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-54")]
    [InlineData("꺼짐", "확실한 실패 1번", "fail", 1, Failed)]
    [InlineData("첫 조사 전", "확실한 실패 1번", "waiting", 1, Retrying)]
    [InlineData("마지막 조사 실패", "확실한 실패 1번", "waiting", 1, Retrying)]
    [InlineData("꺼짐", "확실한 실패 3번", "fail", 3, Failed)]
    [InlineData("마지막 조사 실패", "확실한 실패 3번", "fail", 3, Failed)]
    [InlineData("첫 조사 전", "30초 초과", "time_over", 1, "원격 로드 시간 초과 (30초)")]
    [InlineData("꺼짐", "예외", "fail", 1, "주입 중 예외 (IOException)")]
    [InlineData("꺼짐", "성공 뒤 해제", "fail", 1, Released)]
    [InlineData("첫 조사 전", "성공 뒤 해제", "waiting", 1, "주입을 다시 시도합니다 (" + Released + ")")]
    [InlineData("꺼짐", "성공 뒤 25초 초과 해제", "time_over", 1, "DLL이 보호를 해제했습니다 (" + TimeoutReason + ")")]
    [InlineData("꺼짐", "시도 없이 해제 보고", "fail", 0, Released)]
    public void Build_KnownFailureWithoutProbeResult_IsAnItem(
        string probeState, string situation, string reason, int attempts, string detail)
    {
        var ended = _clock.GetUtcNow();
        Arrange(situation);

        var item = Assert.Single(Build(probeState));

        Assert.Equal(("rpc", (long?)1234, "spoolsv.exe"), (item.Protection, item.ProcessId, item.ProcessName));
        Assert.Equal((reason, attempts, detail), (item.Reason, item.Attempts, item.Detail));
        if (attempts > 0)
        {
            Assert.Equal(ended, item.OccurredAt);
        }
    }

    // Scenario: PORTAL-004/S-54 조사 캐시가 없어도 아는 실패와 스스로 빠진 DLL은 항목이 된다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-54")]
    [InlineData("꺼짐")]
    [InlineData("첫 조사 전")]
    [InlineData("마지막 조사 실패")]
    public async Task Build_LsassSkippedWithoutProbeResult_IsSkippedItem(string probeState)
    {
        var services = new PathServices(_clock, _log, new StatusReasons(_log));
        using var coordinator = new LsassInjectionCoordinator(new CrashMarkerKeeper(FakeCrashMarkerFile.WithValue(3), services), ["rpc"]);
        await using var rig = new RpcJobRig(coordinator);
        rig.Processes.Add(712, "lsass.exe", ProbeSamples.Missing() with { ImagePath = @"C:\Windows\System32\lsass.exe" });
        rig.Tracker.DocumentWritten(Document);
        rig.Start();
        RpcJobRig.Until(() => rig.Log.Warnings.Any(line => line.StartsWith("RPC 중요 프로세스 주입을 건너뜁니다: ", StringComparison.Ordinal)));

        var items = RpcNotAppliedItems.Build(Facts(probeState) with { Apply = rig.Tracker.Snapshot, Attempts = rig.Ledger.Snapshot });

        var item = Assert.Single(items);
        Assert.Equal(((long?)712, "lsass.exe"), (item.ProcessId, item.ProcessName));
        Assert.Equal(("skipped", 0, "크래시 반복 방지 표시 때문에 LSASS를 건너뛰었습니다"), (item.Reason, item.Attempts, item.Detail));
    }

    // Scenario: PORTAL-004/S-55 조사 캐시가 없을 때 성공했거나 현재 문서를 적용한 프로세스는 담지 않는다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-55")]
    [InlineData("꺼짐", "성공, 보고 없음")]
    [InlineData("첫 조사 전", "성공, 보고 없음")]
    [InlineData("꺼짐", "실패 뒤 현재 문서 적용 보고")]
    [InlineData("마지막 조사 실패", "실패 뒤 현재 문서 적용 보고")]
    public void Build_SucceededOrAppliedProcessWithoutProbeResult_IsLeftOut(string probeState, string situation)
    {
        // 견줄 대상 svc(900)는 3번 실패했으므로 항목이 있어야 한다.
        Record(Other, 3, AttemptResult.Failure(AttemptSteps.CreateThread, 5));
        if (situation == "성공, 보고 없음")
        {
            Record(Spool, 1, AttemptResult.Success);
        }
        else
        {
            Record(Spool, 1, AttemptResult.Failure(AttemptSteps.CreateThread, 5));
            _tracker.HandleReport(RpcEvents.Updated(Spool, Document));
        }

        var items = Build(probeState);

        Assert.Equal([900L], items.Select(item => item.ProcessId!.Value));
    }

    private RpcNotAppliedFacts Facts(string probeState) => new()
    {
        Apply = _tracker.Snapshot,
        ProbeOff = probeState == "꺼짐",
        Probe = probeState == "마지막 조사 실패" ? new ProbeSnapshot(ScanResult.Failure("x"), _clock.GetUtcNow()) : null,
        Attempts = _ledger.Snapshot,
    };

    private IReadOnlyList<NotInjectedItem> Build(string probeState) => RpcNotAppliedItems.Build(Facts(probeState));

    private void Record(RpcProcess process, int times, AttemptResult result)
    {
        for (var number = 0; number < times; number++)
        {
            _ledger.Record(new RpcAttemptEnd(process, 1, _clock.GetUtcNow()) { Result = result });
        }
    }

    private void Arrange(string situation)
    {
        switch (situation)
        {
            case "확실한 실패 1번":
                Record(Spool, 1, AttemptResult.Failure(AttemptSteps.CreateThread, 5));
                break;
            case "확실한 실패 3번":
                Record(Spool, 3, AttemptResult.Failure(AttemptSteps.CreateThread, 5));
                break;
            case "30초 초과":
                Record(Spool, 1, AttemptResult.Failure(AttemptSteps.WaitThread, 258));
                break;
            case "예외":
                _ledger.Record(new RpcAttemptEnd(Spool, 1, _clock.GetUtcNow()) { ExceptionType = "IOException" });
                break;
            case "성공 뒤 해제":
                Record(Spool, 1, AttemptResult.Success);
                Release(HookReason);
                break;
            case "성공 뒤 25초 초과 해제":
                Record(Spool, 1, AttemptResult.Success);
                Release(TimeoutReason);
                break;
            case "시도 없이 해제 보고":
                Release(HookReason);
                break;
        }
    }

    // 해제 보고는 시도가 끝난 뒤에 온다. 시각을 옮겨 항목의 시각이 시도 끝 시각임을 가른다.
    private void Release(string reason)
    {
        _clock.Advance(TimeSpan.FromSeconds(1));
        _tracker.HandleReport(RpcEvents.Removed(Spool, reason));
    }
}
