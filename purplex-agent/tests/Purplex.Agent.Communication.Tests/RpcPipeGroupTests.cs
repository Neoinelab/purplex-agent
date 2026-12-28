using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Communication.Tests;

/// <summary>
/// RPC 파이프 서버 묶음의 열기·닫기(RPC-004 BR-22 3번, BR-24). 실제 <c>RpcPipeGroup</c>과 <c>RpcPipeServers</c>를 묶고 파이프 창구만 대역으로 바꾼다.
/// 계약(Core.Startup): <c>IRpcPipeStarter { Task OpenServersAsync(CancellationToken); Task CloseServersAsync(); }</c>, <c>new RpcPipeGroup(RpcPipeServers)</c>.
/// 시간 대기는 모두 상한이 있는 await이다.
/// </summary>
public sealed class RpcPipeGroupTests
{
    private const int ServerCount = 32;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _log = new();

    private static bool WaitUntil(Func<bool> condition) => SpinWait.SpinUntil(condition, Limit);

    // Scenario: RPC-004/S-35 RPC 파이프 묶음은 설정한 수만큼 서버를 열고, 닫으면 연결을 기다리던 서버도 모두 끝난다
    [Fact]
    [Trait("Scenario", "RPC-004/S-35")]
    public async Task OpenThenClose_WaitingServers_AllStartAndCloseFinishes()
    {
        // Given
        var port = new ScriptedRpcPipePort();
        using var group = NewGroup(port);
        // When
        await group.OpenServersAsync(CancellationToken.None);
        var created = WaitUntil(() => port.Created.Count >= ServerCount);
        // Then
        Assert.True(created);
        Assert.Equal(ServerCount, port.Created.Count);
        await group.CloseServersAsync().WaitAsync(Limit);
    }

    // Scenario: RPC-004/S-36 닫은 RPC 파이프 묶음은 다시 열어도 서버를 만들지 않는다
    [Fact]
    [Trait("Scenario", "RPC-004/S-36")]
    public async Task Open_AfterClose_CreatesNoServer()
    {
        // Given
        var port = new ScriptedRpcPipePort();
        using var group = NewGroup(port);
        await group.CloseServersAsync().WaitAsync(Limit);
        // When
        await group.OpenServersAsync(CancellationToken.None);
        await Task.Delay(300);
        // Then
        Assert.Empty(port.Created);
        await group.CloseServersAsync().WaitAsync(Limit);
    }

    // Scenario: RPC-004/S-37 RPC 파이프 묶음을 두 번 열어도 서버 묶음은 하나다
    [Fact]
    [Trait("Scenario", "RPC-004/S-37")]
    public async Task Open_CalledTwice_KeepsSingleServerSet()
    {
        // Given
        var port = new ScriptedRpcPipePort();
        using var group = NewGroup(port);
        // When
        await group.OpenServersAsync(CancellationToken.None);
        await group.OpenServersAsync(CancellationToken.None);
        WaitUntil(() => port.Created.Count >= ServerCount);
        await Task.Delay(300);
        // Then
        Assert.Equal(ServerCount, port.Created.Count);
        await group.CloseServersAsync().WaitAsync(Limit);
    }

    private RpcPipeGroup NewGroup(ScriptedRpcPipePort port)
    {
        var intake = new RpcEventIntake(new RpcEventLineReader(_log), new RpcIntakeLimits(1000, 1024), new RpcLogGate(_clock, _log));
        var servers = new RpcPipeServers(
            port,
            intake,
            new RpcPipeServerOptions
            {
                Profile = ChannelProfiles.RpcProduction,
                MaxInstances = ServerCount,
                Clock = _clock,
                Log = _log,
                CapacityLog = _log,
            });
        return new RpcPipeGroup(servers);
    }
}
