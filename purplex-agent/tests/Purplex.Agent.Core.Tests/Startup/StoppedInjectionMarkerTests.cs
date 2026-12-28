using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Startup;

/// <summary>재시도를 기다리다 서비스가 멈춰도 크래시 방지 표시가 잘못 쌓이지 않는지 확인한다.</summary>
public sealed class StoppedInjectionMarkerTests
{
    [Theory]
    [InlineData(false, AttemptSteps.CompareBuild, null)]
    [InlineData(true, AttemptSteps.CompareBuild, null)]
    [InlineData(false, AttemptSteps.WaitThread, 1)]
    [InlineData(true, AttemptSteps.WaitThread, 1)]
    public async Task 확실한_실패_뒤_멈출_때만_표시를_되돌린다(bool shared, string step, int? expected)
    {
        // 준비: shared는 LDAP·RPC가 표시를 함께 쓰는 조립이다.
        var clock = new ManualTimeProvider();
        var log = new ListAgentLog();
        var services = new PathServices(clock, log, new StatusReasons(log));
        var file = FakeCrashMarkerFile.WithValue(null);
        var keeper = new CrashMarkerKeeper(file, services);
        using var coordinator = new LsassInjectionCoordinator(keeper, ["ldap"]);
        var ports = new NewPathPorts(FakeInjectionAttempt.FailingAt(step), keeper, new ProtectionWaiter(services))
        {
            Coordinator = shared ? coordinator : null,
        };
        using var stop = new CancellationTokenSource();
        var running = new NewInjectionPath(ports, services).InjectAsync(new InjectionRequest(42, @"C:\purplex-ldap.dll"), stop.Token);
        Assert.Equal(1, file.Value);
        // 실행: 첫 시도가 실패하고 5초를 기다리는 중에 멈춘다.
        await stop.CancelAsync();
        Assert.False(await running.WaitAsync(TimeSpan.FromSeconds(5)));
        // 확인
        Assert.Equal(expected, file.Value);
    }
}
