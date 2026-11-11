using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Probing;

/// <summary>
/// 적용 보고와 injected 비교(RPC-002 3.6절). 실제 <see cref="RpcApplyTracker"/>와 <see cref="StatusReasons"/>를 쓰고,
/// 조사 결과는 <c>ProbeOutcomeRecorder.Record(ScanResult)</c>로 넣는다. 첫 성공 조사는 직전 성공 조사가 없으므로 비교하지 않는다(BR-35).
/// </summary>
public sealed class ApplyReportComparisonTests : IAsyncDisposable
{
    private const string Hash = "00c1a2b3d4e5f607";
    private const string Prefix = "RPC rules not applied by hook: ";

    private static readonly RpcPublishedDocument Doc7 = new(7, Hash, 2);
    private static readonly RpcPublishedDocument Doc8 = new(8, "00c1a2b3d4e5f608", 2);

    private readonly ProbeRig _rig = new();

    public ValueTask DisposeAsync() => _rig.DisposeAsync();

    // Scenario: RPC-002/S-30 두 번 연속 injected인데 보고가 없으면 사유를 켠다
    [Fact]
    [Trait("Scenario", "RPC-002/S-30")]
    public void Record_InjectedTwiceWithoutReport_TurnsNoReportReasonOn()
    {
        _rig.Tracker.DocumentWritten(Doc7);
        _rig.Tracker.HandleReport(RpcEvents.Updated(new RpcProcess("svchost.exe", 2210), Doc7));
        _rig.Recorder.Record(Both());

        _rig.Recorder.Record(Both());

        Assert.Equal($"{Prefix}적용 보고 없음 (일련번호 7, 프로세스 spoolsv.exe(1234))", _rig.NoReport);
    }

    // Scenario: RPC-002/S-31 이번에 처음 injected인 프로세스는 한 번 봐준다
    [Fact]
    [Trait("Scenario", "RPC-002/S-31")]
    public void Record_FirstTimeInjected_IsGivenOneIntervalOfGrace()
    {
        _rig.Tracker.DocumentWritten(Doc7);
        _rig.Recorder.Record(ProbeSamples.Nothing());

        _rig.Recorder.Record(ProbeSamples.InjectedScan((1234, "spoolsv.exe")));

        Assert.Null(_rig.NoReport);
    }

    // Scenario: RPC-002/S-32 직전 조사 뒤 새 문서를 썼으면 이번에는 비교하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-32")]
    public void Record_NewDocumentWrittenSinceLastScan_SkipsComparison()
    {
        _rig.Tracker.DocumentWritten(Doc7);
        _rig.Recorder.Record(ProbeSamples.InjectedScan((1234, "spoolsv.exe")));
        _rig.Tracker.DocumentWritten(Doc8);

        _rig.Recorder.Record(ProbeSamples.InjectedScan((1234, "spoolsv.exe")));

        Assert.Null(_rig.NoReport);
    }

    // Scenario: RPC-002/S-54 새 문서 때문에 건너뛴 다음 조사에서는 비교한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-54")]
    public void Record_ScanAfterSkippedComparison_ComparesAgainstNewSequence()
    {
        _rig.Tracker.DocumentWritten(Doc7);
        _rig.Recorder.Record(ProbeSamples.InjectedScan((1234, "spoolsv.exe")));
        _rig.Tracker.DocumentWritten(Doc8);
        _rig.Recorder.Record(ProbeSamples.InjectedScan((1234, "spoolsv.exe")));

        _rig.Recorder.Record(ProbeSamples.InjectedScan((1234, "spoolsv.exe")));

        Assert.Equal($"{Prefix}적용 보고 없음 (일련번호 8, 프로세스 spoolsv.exe(1234))", _rig.NoReport);
    }

    // Scenario: RPC-002/S-33 비교는 현재 문서와 세 집합을 바꾸지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-33")]
    public void Record_Comparison_LeavesDocumentAndThreeSetsUnchanged()
    {
        _rig.Tracker.DocumentWritten(Doc7);
        _rig.Tracker.HandleReport(RpcEvents.Updated(new RpcProcess("svchost.exe", 2210), Doc7));
        _rig.Recorder.Record(Both());

        _rig.Recorder.Record(Both());

        Assert.Equal(Doc7, _rig.Tracker.Current);
        Assert.Equal([new RpcProcess("svchost.exe", 2210)], _rig.Tracker.Applied);
        Assert.Empty(_rig.Tracker.Rejected);
        Assert.Empty(_rig.Tracker.Mismatched);
    }

    // Scenario: RPC-002/S-34 모두 보고하면 사유가 꺼진다
    [Fact]
    [Trait("Scenario", "RPC-002/S-34")]
    public void Record_AfterEveryInjectedProcessReported_ReasonTurnsOff()
    {
        _rig.Tracker.DocumentWritten(Doc7);
        _rig.Recorder.Record(ProbeSamples.InjectedScan((1234, "spoolsv.exe")));
        _rig.Recorder.Record(ProbeSamples.InjectedScan((1234, "spoolsv.exe")));
        Assert.NotNull(_rig.NoReport);
        _rig.Tracker.HandleReport(RpcEvents.Updated(new RpcProcess("spoolsv.exe", 1234), Doc7));

        _rig.Recorder.Record(ProbeSamples.InjectedScan((1234, "spoolsv.exe")));

        Assert.Null(_rig.NoReport);
    }

    // Scenario: RPC-002/S-35 RPC 문서가 없으면 비교하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-35")]
    public void Record_NoDocumentWritten_TurnsNoReasonOn()
    {
        _rig.Recorder.Record(ProbeSamples.InjectedScan((1234, "spoolsv.exe")));

        _rig.Recorder.Record(ProbeSamples.InjectedScan((1234, "spoolsv.exe")));

        Assert.Null(_rig.NoReport);
    }

    // Scenario: RPC-002/S-53 조사가 실패한 뒤 첫 성공 조사에서는 사유를 그대로 둔다
    [Fact]
    [Trait("Scenario", "RPC-002/S-53")]
    public void Record_FailureThenFirstSuccess_KeepsExistingReason()
    {
        _rig.Tracker.DocumentWritten(Doc7);
        _rig.Tracker.UpdateMissing([new RpcProcess("spoolsv.exe", 1234)]);
        var expected = $"{Prefix}적용 보고 없음 (일련번호 7, 프로세스 spoolsv.exe(1234))";
        Assert.Equal(expected, _rig.NoReport);
        _rig.Recorder.Record(ScanResult.Failure("프로세스 목록을 읽지 못했습니다 (오류 5)"));

        _rig.Recorder.Record(ProbeSamples.InjectedScan((1234, "spoolsv.exe"), (2210, "svchost.exe")));

        Assert.Equal(expected, _rig.NoReport);
    }

    // Scenario: RPC-002/S-30 두 번 연속 injected인데 보고가 없으면 사유를 켠다
    [Fact]
    [Trait("Scenario", "RPC-002/S-30")]
    public void UpdateMissingIfCurrent_SameSequence_AppliesAndTurnsReasonOn()
    {
        _rig.Tracker.DocumentWritten(Doc7);

        var applied = _rig.Tracker.UpdateMissingIfCurrent(7, [new RpcProcess("spoolsv.exe", 1234)]);

        Assert.True(applied);
        Assert.Equal($"{Prefix}적용 보고 없음 (일련번호 7, 프로세스 spoolsv.exe(1234))", _rig.NoReport);
    }

    // Scenario: RPC-002/S-32 직전 조사 뒤 새 문서를 썼으면 이번에는 비교하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-32")]
    public void UpdateMissingIfCurrent_NewerDocumentWritten_ReturnsFalseAndKeepsReasonOff()
    {
        _rig.Tracker.DocumentWritten(Doc7);
        _rig.Tracker.DocumentWritten(Doc8);

        var applied = _rig.Tracker.UpdateMissingIfCurrent(7, [new RpcProcess("spoolsv.exe", 1234)]);

        Assert.False(applied);
        Assert.Null(_rig.NoReport);
    }

    private static ScanResult Both() => ProbeSamples.InjectedScan((1234, "spoolsv.exe"), (2210, "svchost.exe"));
}
