using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Service.Tests.Hosting;

public sealed class RetryStopTests
{
    [Fact]
    [Trait("Scenario", "LDAP-002/S-42")]
    public async Task Runner_StopDuringRetry_DoesNotAttemptAgainOrSetReason()
    {
        var attempt = FakeInjectionAttempt.FailingAt(AttemptSteps.OpenTarget);
        var services = new PathServices(new ManualTimeProvider(), new ListAgentLog(), new StatusReasons(new ListAgentLog()));
        var keeper = new CrashMarkerKeeper(FakeCrashMarkerFile.WithValue(null), services);
        var path = new NewInjectionPath(new NewPathPorts(attempt, keeper, new ProtectionWaiter(services)), services);
        using var stop = new CancellationTokenSource();
        var running = path.InjectAsync(new InjectionRequest(42, @"C:\purplex-ldap.dll"), stop.Token);
        Assert.Equal(1, attempt.Calls);

        await stop.CancelAsync();
        Assert.False(await running.WaitAsync(TimeSpan.FromSeconds(5)));

        Assert.Equal(1, attempt.Calls);
        Assert.Null(services.Reasons.Get(StatusReasonSlot.Injection));
    }
}
