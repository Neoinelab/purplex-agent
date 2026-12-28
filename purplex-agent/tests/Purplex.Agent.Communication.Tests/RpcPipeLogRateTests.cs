using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Communication.Tests;

/// <summary>
/// RPC 파이프에서 생기는 경고의 빈도 제한(RPC-001 BR-66). 계약: Core의 <c>RpcLogGate(TimeProvider, IAgentLog)</c>,
/// <c>RpcEventIntake(RpcEventLineReader, RpcIntakeLimits, RpcLogGate)</c>가 ProcessID 다름 경고를 제한한다.
/// 연결 PID 묻기 실패 경고는 <c>RpcPipeServerOptions.Log</c>로 나가므로, 시작 경로 연결은 그 자리에 <c>gate.For(RpcLogKind.ConnectionPid)</c>를 넘겨야 한다.
/// </summary>
public sealed class RpcPipeLogRateTests
{
    private const string ForeignPrefix = "RPC 이벤트의 ProcessID가 연결한 프로세스와 다릅니다";
    private const string PidFailure = "RPC 이벤트 연결의 프로세스 번호를 얻지 못해 연결을 끊었습니다 (오류 6)";

    private readonly SettableClock _clock = new();
    private readonly ListAgentLog _log = new();

    private static bool WaitUntil(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(5));

    // Scenario: RPC-001/S-69 ProcessID가 다른 줄의 경고는 연결마다 한 번이고 그 위에 60초 제한을 더한다
    [Fact]
    [Trait("Scenario", "RPC-001/S-69")]
    public async Task Run_ForeignProcessIdLinesOnThreeConnections_WarnsAtZeroAndSixtyOneWithCount()
    {
        var listeners = new[] { new ScriptedRpcListener(100), new ScriptedRpcListener(200), new ScriptedRpcListener(300) };
        var port = new ScriptedRpcPipePort(listeners);
        var gate = new RpcLogGate(_clock, _log);
        var intake = new RpcEventIntake(new RpcEventLineReader(gate.For(RpcLogKind.UnreadableLine)), new RpcIntakeLimits(1000, 1024), gate);
        var (run, stop) = Start(port, intake, _log);
        Assert.True(WaitUntil(() => port.Created.Count >= 1));

        _clock.SetSeconds(0);
        listeners[0].Connect();
        await listeners[0].SendAsync([.. RpcEvents.CallLine(1), (byte)'\n']);
        await listeners[0].SendAsync([.. RpcEvents.CallLine(2), (byte)'\n']);
        listeners[0].Hangup();
        Assert.True(WaitUntil(() => port.Created.Count >= 2));

        _clock.SetSeconds(1);
        listeners[1].Connect();
        await listeners[1].SendAsync([.. RpcEvents.CallLine(3), (byte)'\n']);
        listeners[1].Hangup();
        Assert.True(WaitUntil(() => port.Created.Count >= 3));

        _clock.SetSeconds(61);
        listeners[2].Connect();
        await listeners[2].SendAsync([.. RpcEvents.CallLine(4), (byte)'\n']);
        await Finish(run, stop);

        Assert.Equal(0, intake.ReceiveCount);
        Assert.Equal(4, intake.FailedCount);
        Assert.Equal(
            [
                $"{ForeignPrefix} (줄 1, 연결 100)",
                $"{ForeignPrefix} (줄 4, 연결 300) (앞선 60초 동안 1건 더)",
            ],
            _log.Warnings);
    }

    // Scenario: RPC-001/S-70 연결 PID를 얻지 못한 경고는 60초에 한 번만 남기지만 연결은 매번 끊는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-70")]
    public async Task Run_ProcessIdLookupFailsFourTimes_DisconnectsEveryConnectionButWarnsTwice()
    {
        var listeners = Enumerable.Range(0, 4).Select(_ => new ScriptedRpcListener(0, pidErrorCode: 6)).ToArray();
        var port = new ScriptedRpcPipePort(listeners);
        var gate = new RpcLogGate(_clock, _log);
        var intake = new RpcEventIntake(new RpcEventLineReader(gate.For(RpcLogKind.UnreadableLine)), new RpcIntakeLimits(1000, 1024), gate);
        var (run, stop) = Start(port, intake, gate.For(RpcLogKind.ConnectionPid));
        Assert.True(WaitUntil(() => port.Created.Count >= 1));

        var seconds = new[] { 0, 1, 2, 65 };
        for (var index = 0; index < listeners.Length; index++)
        {
            _clock.SetSeconds(seconds[index]);
            listeners[index].Connect();
            Assert.True(WaitUntil(() => port.Created.Count >= index + 2));
        }

        await Finish(run, stop);

        Assert.All(listeners, listener => Assert.True(listener.Disconnected));
        Assert.True(port.Created.Count >= 5);
        Assert.Equal([PidFailure, PidFailure + " (앞선 60초 동안 2건 더)"], _log.Warnings);
    }

    private (Task Run, CancellationTokenSource Stop) Start(ScriptedRpcPipePort port, RpcEventIntake intake, IAgentLog connectionLog)
    {
        var servers = new RpcPipeServers(
            port,
            intake,
            new RpcPipeServerOptions
            {
                Profile = ChannelProfiles.RpcProduction,
                MaxInstances = 1,
                Clock = _clock,
                Log = connectionLog,
                CapacityLog = new ListAgentLog(),
            });
        var stop = new CancellationTokenSource();
        return (servers.RunAsync(stop.Token), stop);
    }

    private static async Task Finish(Task run, CancellationTokenSource stop)
    {
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        stop.Dispose();
    }
}
