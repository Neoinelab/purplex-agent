using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Communication.Tests;

/// <summary>RPC 파이프의 빈자리가 없어지면 운영자가 유실 가능성을 로그로 알 수 있는지 확인한다.</summary>
public sealed class RpcConnectionCapacityTests
{
    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _pidLog = new();
    private readonly ListAgentLog _capacityLog = new();

    [Fact]
    public async Task 빈자리가_남으면_경고하지_않고_모두_차면_한_번_경고한다()
    {
        // 준비
        var first = new ScriptedRpcListener(100);
        var second = new ScriptedRpcListener(200);
        var (run, stop) = Start([first, second]);
        // 실행
        await ConnectAsync(first);
        var beforeFull = _capacityLog.Warnings.Count;
        await ConnectAsync(second);
        await Finish(run, stop);
        // 확인
        Assert.Equal(0, beforeFull);
        Assert.Equal(
            "RPC 이벤트 파이프 연결 2개를 모두 쓰고 있습니다. 더 연결하려는 프로세스의 이벤트와 적용 보고가 빠질 수 있습니다. RpcPipeMaxInstances를 늘리세요 (최대 254)",
            Assert.Single(_capacityLog.Warnings));
        Assert.Empty(_pidLog.Warnings);
    }

    [Theory]
    [InlineData(599, 1)]
    [InlineData(600, 2)]
    public async Task 끊겼다가_다시_차면_10분이_지났을_때만_또_경고한다(int seconds, int warnings)
    {
        // 준비: 자리 둘이 모두 찼다가 하나가 끊긴다.
        var staying = new ScriptedRpcListener(100);
        var leaving = new ScriptedRpcListener(200);
        var returning = new ScriptedRpcListener(300);
        var (run, stop) = Start([staying, leaving, returning]);
        await ConnectAsync(staying);
        await ConnectAsync(leaving);
        leaving.Hangup();
        Assert.True(SpinWait.SpinUntil(() => leaving.Disconnected, TimeSpan.FromSeconds(5)));
        _clock.Advance(TimeSpan.FromSeconds(seconds));
        // 실행
        await ConnectAsync(returning);
        await Finish(run, stop);
        // 확인
        Assert.Equal(warnings, _capacityLog.Warnings.Count);
    }

    // 조각 하나가 처리될 때까지 기다리면 그 앞의 연결 알림도 끝난 것이다.
    private static Task ConnectAsync(ScriptedRpcListener listener)
    {
        listener.Connect();
        return listener.SendAsync("\n");
    }

    private (Task Run, CancellationTokenSource Stop) Start(ScriptedRpcListener[] listeners)
    {
        var options = new RpcPipeServerOptions
        {
            Profile = ChannelProfiles.RpcProduction,
            MaxInstances = 2,
            Clock = _clock,
            Log = _pidLog,
            CapacityLog = _capacityLog,
        };
        var stop = new CancellationTokenSource();
        return (new RpcPipeServers(new ScriptedRpcPipePort(listeners), new IgnoringSource(), options).RunAsync(stop.Token), stop);
    }

    private static async Task Finish(Task run, CancellationTokenSource stop)
    {
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        stop.Dispose();
    }

    private sealed class IgnoringSource : IRpcConnectionSource, IRpcLineSink
    {
        public IRpcLineSink OpenConnection(uint processId) => this;

        public void Accept(ReadOnlySpan<byte> line)
        {
        }
    }
}
