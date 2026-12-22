using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Probing;

/// <summary>
/// 로그 수준 Debug에서 DLL 연결과 적용 보고를 따라갈 수 있게 사건마다 진단 줄을 남긴다.
/// 보고가 없는 원인이 DLL 쪽인지 에이전트 판단인지 로그만으로 가리려는 것이다.
/// </summary>
public sealed class RpcDiagnosticTraceTests
{
    private static readonly RpcProcess Updater = new("MusNotification.exe", 1136);
    private static readonly RpcPublishedDocument Doc = new(3, "00c1a2b3d4e5f607", 2);

    private readonly ListDiagnosticTrace _trace = new();

    private RpcEventIntake NewIntake()
    {
        var gate = new RpcLogGate(new SettableClock(), new ListAgentLog());
        return new RpcEventIntake(new RpcEventLineReader(gate.For(RpcLogKind.UnreadableLine)), new RpcIntakeLimits(100, 1024), gate) { Trace = _trace };
    }

    [Fact]
    public void OpenConnection_WithTrace_WritesConnectionProcessId()
    {
        var intake = NewIntake();

        intake.OpenConnection(1136);

        Assert.Contains(_trace.Lines, line => line.Contains("파이프 연결을 받았습니다 (연결 PID 1136)", StringComparison.Ordinal));
    }

    [Fact]
    public void Accept_ManagementLineFromConnectedProcess_WritesOperationProcessAndSequence()
    {
        var intake = NewIntake();
        var connection = intake.OpenConnection((uint)Updater.ProcessId);

        connection.Accept(RpcEvents.ManagementLine("config_updated", Updater, Doc));

        Assert.Contains(_trace.Lines, line => line.Contains("관리 보고를 받았습니다 (config_updated, 프로세스 MusNotification.exe(1136), 일련번호 3", StringComparison.Ordinal));
    }

    [Fact]
    public void Accept_LineWithOtherProcessId_WritesDroppedLineEveryTime()
    {
        var intake = NewIntake();
        var connection = intake.OpenConnection(4000);

        connection.Accept(RpcEvents.ManagementLine("config_updated", Updater, Doc));
        connection.Accept(RpcEvents.ManagementLine("config_updated", Updater, Doc));

        Assert.Equal(2, _trace.Lines.Count(line => line.Contains("연결 PID와 다른 줄을 버렸습니다 (연결 4000, 줄 1136", StringComparison.Ordinal)));
    }

    [Fact]
    public void Accept_WithoutTrace_StillKeepsManagementLine()
    {
        var gate = new RpcLogGate(new SettableClock(), new ListAgentLog());
        var intake = new RpcEventIntake(new RpcEventLineReader(gate.For(RpcLogKind.UnreadableLine)), new RpcIntakeLimits(100, 1024), gate);

        intake.OpenConnection((uint)Updater.ProcessId).Accept(RpcEvents.ManagementLine("config_updated", Updater, Doc));

        Assert.Equal(1, intake.ManagementCount);
    }

    [Fact]
    public void HandleReport_SequenceDiffersFromCurrentDocument_WritesIgnoredReport()
    {
        var tracker = new RpcApplyTracker(new RpcApplyTrackerOptions { Reasons = new StatusReasons(new ListAgentLog()), Log = new ListAgentLog(), Trace = _trace });
        tracker.DocumentWritten(Doc);

        tracker.HandleReport(RpcEvents.Updated(Updater, new RpcPublishedDocument(2, "00c1a2b3d4e5f607", 2)));

        Assert.Contains(_trace.Lines, line => line.Contains("일련번호가 현재 문서와 달라 보고를 무시했습니다", StringComparison.Ordinal) && line.Contains("보고 2, 현재 3", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Record_TwoScansWithInjectedProcessWithoutReport_WritesCountsAndMissingProcess()
    {
        await using var rig = new ProbeRig();
        rig.Tracker.DocumentWritten(Doc);
        var recorder = new ProbeOutcomeRecorder(rig.Reasons, rig.Tracker, rig.Clock) { Trace = _trace };
        var scan = ScanResult.Success([new ClassifiedProcess(ProcessClass.Injected, Updater), new ClassifiedProcess(ProcessClass.Protected, new RpcProcess("sppsvc.exe", 700))]);

        recorder.Record(scan);
        recorder.Record(scan);

        Assert.Contains(_trace.Lines, line => line.Contains("조사 결과 (주입됨 1, 안 들어감 0, 보호됨 1", StringComparison.Ordinal) && line.Contains("새로 주입됨 [MusNotification.exe(1136)]", StringComparison.Ordinal));
        Assert.Contains(_trace.Lines, line => line.Contains("직전 조사가 없거나 문서가 바뀜", StringComparison.Ordinal));
        Assert.Contains(_trace.Lines, line => line.Contains("두 번 연속 주입됨 1, 보고 없음 1) [MusNotification.exe(1136)]", StringComparison.Ordinal));
    }
}
