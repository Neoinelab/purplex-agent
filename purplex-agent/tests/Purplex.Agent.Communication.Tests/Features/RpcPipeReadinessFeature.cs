using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Communication.Tests.Features;

public sealed class RpcPipeReadinessFeature
{
    // Scenario: RPC-002/S-70 통로 실패 뒤 복구되면 미시도 대상을 확인한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-70")]
    public async Task Run_FirstCreationFails_BecomesReadyAfterRetryWithoutConnection()
    {
        // Given
        var clock = new ManualTimeProvider();
        var log = new ListAgentLog();
        var port = new ScriptedRpcPipePort(failOnCalls: [1]);
        var intake = new RpcEventIntake(new RpcEventLineReader(log), new RpcIntakeLimits(1000, 1024), new RpcLogGate(clock, log));
        var servers = new RpcPipeServers(port, intake, new RpcPipeServerOptions
        {
            Profile = ChannelProfiles.RpcProduction,
            MaxInstances = 1,
            Clock = clock,
            Log = log,
            CapacityLog = log,
        });
        using var stop = new CancellationTokenSource();
        var running = servers.RunAsync(stop.Token);
        Assert.False(servers.HasCreated);
        Assert.True(SpinWait.SpinUntil(() => clock.ActiveTimerCount > 0, TimeSpan.FromSeconds(5)));
        // When
        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.True(SpinWait.SpinUntil(() => servers.HasCreated, TimeSpan.FromSeconds(5)));
        // Then
        Assert.Equal(2, port.Created.Count);
        Assert.False(running.IsCompleted);
        await stop.CancelAsync();
        await running.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
