using System.Globalization;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Communication.Tests;

/// <summary>
/// RPC 파이프 서버 여러 개와 연결 PID 확인(RPC-001 BR-29~31). 계약(Communication.Pipes):
/// <c>IRpcPipePort.Create(string pipeName, int maxInstances)</c>, <c>RpcPipeServerOptions { Profile, MaxInstances, Clock, Log }</c>,
/// <c>RpcPipeServers(IRpcPipePort, IRpcConnectionSource, RpcPipeServerOptions)</c>의 <c>Task RunAsync(CancellationToken)</c>.
/// 연결 PID를 줄 입구에 잇는 쪽은 Core의 <c>IRpcConnectionSource.OpenConnection(uint)</c>(<c>RpcEventIntake</c>)다.
/// </summary>
public sealed class RpcPipeServersTests
{
    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _log = new();

    private static bool WaitUntil(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(5));

    // Scenario: RPC-001/S-22 연결 PID와 다른 ProcessID의 줄은 버리고 연결마다 한 번만 경고한다
    [Fact]
    [Trait("Scenario", "RPC-001/S-22")]
    public async Task Run_LinesWithOtherProcessId_AreDroppedAndWarnedOncePerConnection()
    {
        var listener = new ScriptedRpcListener(5678);
        var (intake, run, stop) = Start(new ScriptedRpcPipePort([listener]), 1);
        listener.Connect();

        await listener.SendAsync(RpcEvents.CallLine(1234));
        await listener.SendAsync("\n"u8.ToArray());
        await listener.SendAsync([.. RpcEvents.CallLine(1234), (byte)'\n', .. RpcEvents.CallLine(5678), (byte)'\n']);
        await Finish(run, stop);

        Assert.Equal(1, intake.ReceiveCount);
        Assert.True(intake.TryTakeGeneral(out var entry));
        Assert.Equal(5678, entry!.ProcessId);
        Assert.Equal(2, intake.FailedCount);
        Assert.Single(_log.Warnings, "RPC 이벤트의 ProcessID가 연결한 프로세스와 다릅니다 (줄 1234, 연결 5678)");
    }

    // Scenario: RPC-001/S-23 연결 PID를 얻지 못하면 연결을 끊고 다음 연결을 기다린다
    [Fact]
    [Trait("Scenario", "RPC-001/S-23")]
    public async Task Run_ProcessIdLookupFails_DisconnectsWarnsAndWaitsForNextConnection()
    {
        var listener = new ScriptedRpcListener(0, pidErrorCode: 6);
        var port = new ScriptedRpcPipePort([listener]);
        var (intake, run, stop) = Start(port, 1);

        listener.Connect();
        var created = WaitUntil(() => port.Created.Count >= 2);
        await Finish(run, stop);

        Assert.True(created);
        Assert.True(listener.Disconnected);
        Assert.Contains("RPC 이벤트 연결의 프로세스 번호를 얻지 못해 연결을 끊었습니다 (오류 6)", _log.Warnings);
        Assert.Equal(0, intake.ReceiveCount);
    }

    // Scenario: RPC-001/S-24 두 연결이 번갈아 보낸 조각은 연결마다 따로 줄이 된다
    [Fact]
    [Trait("Scenario", "RPC-001/S-24")]
    public async Task Run_TwoConnectionsInterleaveChunks_EachLineArrivesIntact()
    {
        var first = new ScriptedRpcListener(100);
        var second = new ScriptedRpcListener(200);
        var port = new ScriptedRpcPipePort([first, second]);
        var (intake, run, stop) = Start(port, 2);
        Assert.True(WaitUntil(() => port.Created.Count >= 2));
        first.Connect();
        second.Connect();
        var lineA = RpcEvents.CallLine(100);
        var lineB = RpcEvents.CallLine(200);

        await first.SendAsync(lineA[..(lineA.Length / 2)]);
        await second.SendAsync([.. lineB, (byte)'\n']);
        await first.SendAsync([.. lineA[(lineA.Length / 2)..], (byte)'\n']);
        await Finish(run, stop);

        Assert.True(intake.TryTakeGeneral(out var one));
        Assert.True(intake.TryTakeGeneral(out var two));
        Assert.Equal([200L, 100L], new[] { one!.ProcessId, two!.ProcessId });
        Assert.Equal(0, intake.FailedCount);
    }

    // Scenario: RPC-001/S-25 RPC 파이프 서버는 설정 수만큼 만들고 LDAP 파이프는 하나이다
    [Theory]
    [Trait("Scenario", "RPC-001/S-25")]
    [InlineData(1)]
    [InlineData(32)]
    [InlineData(254)]
    public async Task Run_ConfiguredInstances_CreatesThatManyRpcPipesAndOneLdapPipe(int instances)
    {
        var rpcPort = new ScriptedRpcPipePort();
        var ldapPort = new CountingLdapPort();
        var (_, run, stop) = Start(rpcPort, instances);
        var ldap = new EventPipeServer(ldapPort, new SilentObserver(), _clock).RunAsync(stop.Token);

        Assert.True(WaitUntil(() => rpcPort.Created.Count >= instances && ldapPort.Calls >= 1));
        await Task.Delay(100);
        await Finish(run, stop);
        await ldap.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(instances, rpcPort.Created.Count);
        Assert.All(rpcPort.Created, created => Assert.Equal((@"\\.\pipe\PurplexRpcEvents", instances), created));
        Assert.Equal(1, ldapPort.Calls);
    }

    // Scenario: RPC-001/S-26 한 서버의 만들기가 실패해도 다른 서버는 계속 받고 실패한 서버는 10초 뒤 다시 만든다
    [Fact]
    [Trait("Scenario", "RPC-001/S-26")]
    public async Task Run_OneCreateFails_OthersKeepServingAndFailedOneRetriesAfterTenSeconds()
    {
        var listeners = new[] { new ScriptedRpcListener(300), new ScriptedRpcListener(400) };
        var port = new ScriptedRpcPipePort(listeners, failOnCalls: [2]);
        var (intake, run, stop) = Start(port, 3);
        Assert.True(WaitUntil(() => port.Created.Count >= 3 && _clock.ActiveTimerCount > 0));

        listeners[0].Connect();
        await listeners[0].SendAsync([.. RpcEvents.CallLine(300), (byte)'\n']);
        Assert.Equal(1, intake.ReceiveCount);
        _clock.Advance(TimeSpan.FromSeconds(10));
        var retried = WaitUntil(() => port.Created.Count >= 4);
        await Finish(run, stop);

        Assert.True(retried);
    }

    private (RpcEventIntake Intake, Task Run, CancellationTokenSource Stop) Start(ScriptedRpcPipePort port, int instances)
    {
        var intake = new RpcEventIntake(new RpcEventLineReader(_log), new RpcIntakeLimits(1000, 1024), new RpcLogGate(_clock, _log));
        var servers = new RpcPipeServers(
            port,
            intake,
            new RpcPipeServerOptions
            {
                Profile = ChannelProfiles.RpcProduction,
                MaxInstances = instances,
                Clock = _clock,
                Log = _log,
                CapacityLog = _log,
            });
        var stop = new CancellationTokenSource();
        return (intake, servers.RunAsync(stop.Token), stop);
    }

    private static async Task Finish(Task run, CancellationTokenSource stop)
    {
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        stop.Dispose();
    }

    private sealed class CountingLdapPort : IEventPipePort
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public IEventPipeListener Create()
        {
            Interlocked.Increment(ref _calls);
            return new ScriptedRpcListener(0);
        }
    }

    private sealed class SilentObserver : IPipeServerObserver
    {
        public void LineReceived(ReadOnlyMemory<byte> line)
        {
        }

        public void ConnectionChanged(bool connected)
        {
        }
    }
}
