using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>
/// RPC 적용 보고 로그의 빈도 제한(RPC-001 BR-66). 계약(Core.Applying): <c>RpcApplyTrackerOptions.Gate</c>(<c>RpcLogGate?</c>)가 있으면
/// 적용·불일치·거부·큰 일련번호 로그를 <c>Gate.For(종류)</c>로 남긴다. 집합과 상태 사유는 로그와 상관없이 모든 보고로 바뀐다.
/// </summary>
public sealed class RpcApplyLogRateTests
{
    private const string Prefix = "RPC rules not applied by hook: ";
    private const string Hash7 = RpcGatedFlow.Hash7;

    private static readonly RpcPublishedDocument Doc7 = new(7, Hash7, 2);
    private static readonly RpcProcess[] Senders = [new("a.exe", 11), new("b.exe", 12), new("c.exe", 13)];
    private static readonly string Where = $"일련번호 7, 해시 {Hash7}, 프로세스 a.exe(11), b.exe(12), c.exe(13)";

    private readonly SettableClock _clock = new();
    private readonly ListAgentLog _log = new();
    private readonly StatusReasons _reasons = new(new ListAgentLog());
    private readonly RpcApplyTracker _tracker;

    public RpcApplyLogRateTests()
    {
        _tracker = new RpcApplyTracker(new RpcApplyTrackerOptions { Reasons = _reasons, Log = _log, Gate = new RpcLogGate(_clock, _log) });
        _tracker.DocumentWritten(Doc7);
    }

    private string? Reason => _reasons.Get(StatusReasonSlot.RpcRulesNotApplied);

    // Scenario: RPC-001/S-65 적용 보고 로그는 종류마다 60초에 한 번이지만 집합과 상태 사유는 모든 보고로 바뀐다
    [Fact]
    [Trait("Scenario", "RPC-001/S-65")]
    public void HandleReport_ThreeAppliedReportsInOneSecond_LogsOnceButAppliesAll()
    {
        foreach (var sender in Senders)
        {
            _tracker.HandleReport(RpcEvents.Updated(sender, Doc7));
        }

        Assert.Equal(["RPC 규칙 문서를 적용했습니다 (일련번호 7, 프로세스 a.exe(11))"], _log.Infos);
        Assert.Equal(Senders, _tracker.Applied);
        Assert.Null(Reason);
    }

    // Scenario: RPC-001/S-65 적용 보고 로그는 종류마다 60초에 한 번이지만 집합과 상태 사유는 모든 보고로 바뀐다
    [Fact]
    [Trait("Scenario", "RPC-001/S-65")]
    public void HandleReport_ThreeMismatchReportsInOneSecond_LogsOnceButRecordsAll()
    {
        foreach (var sender in Senders)
        {
            _tracker.HandleReport(RpcEvents.Updated(sender, Doc7) with { RuleCount = 3 });
        }

        Assert.Equal(["RPC 적용 보고의 해시가 다릅니다 (일련번호 7, 프로세스 a.exe(11))"], _log.Warnings);
        Assert.Equal(Senders, _tracker.Mismatched);
        Assert.Equal($"{Prefix}해시 불일치 (일련번호 7, 프로세스 a.exe(11), b.exe(12), c.exe(13))", Reason);
    }

    // Scenario: RPC-001/S-65 적용 보고 로그는 종류마다 60초에 한 번이지만 집합과 상태 사유는 모든 보고로 바뀐다
    [Fact]
    [Trait("Scenario", "RPC-001/S-65")]
    public void HandleReport_ThreeRejectionsInOneSecond_LogsOnceButRejectsAll()
    {
        foreach (var sender in Senders)
        {
            _tracker.HandleReport(RpcEvents.Rejected(sender, Doc7, "r"));
        }

        Assert.Equal([$"RPC 규칙 문서를 프로세스가 거부했습니다 (일련번호 7, 해시 {Hash7}, 프로세스 a.exe(11)): r"], _log.Warnings);
        Assert.Equal(Senders, _tracker.Rejected);
        Assert.Equal($"{Prefix}DLL이 거부함 ({Where}): r", Reason);
    }

    // Scenario: RPC-001/S-65 적용 보고 로그는 종류마다 60초에 한 번이지만 집합과 상태 사유는 모든 보고로 바뀐다
    [Fact]
    [Trait("Scenario", "RPC-001/S-65")]
    public void HandleReport_ThreeReportsWithLargerSequence_LogsOnceAndChangesNothing()
    {
        var future = new RpcPublishedDocument(9, Hash7, 2);

        foreach (var sender in Senders)
        {
            _tracker.HandleReport(RpcEvents.Updated(sender, future));
        }

        Assert.Equal(["RPC 적용 보고의 일련번호가 현재 문서와 맞지 않습니다 (보고 9, 현재 7, 프로세스 a.exe(11))"], _log.Warnings);
        Assert.Empty(_tracker.Applied);
        Assert.Empty(_tracker.Mismatched);
        Assert.Empty(_tracker.Rejected);
        Assert.Null(Reason);
    }

    // Scenario: RPC-001/S-66 종류가 다른 로그는 따로 세어 각자 남는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-66")]
    public void HandleReport_RejectionThenMismatchWithinOneMinute_LogsBothKinds()
    {
        _clock.SetSeconds(0);
        _tracker.HandleReport(RpcEvents.Rejected(Senders[0], Doc7, "r"));
        _clock.SetSeconds(1);
        _tracker.HandleReport(RpcEvents.Updated(Senders[1], Doc7) with { RuleCount = 3 });

        Assert.Contains($"RPC 규칙 문서를 프로세스가 거부했습니다 (일련번호 7, 해시 {Hash7}, 프로세스 a.exe(11)): r", _log.Warnings);
        Assert.Contains("RPC 적용 보고의 해시가 다릅니다 (일련번호 7, 프로세스 b.exe(12))", _log.Warnings);
    }
}
