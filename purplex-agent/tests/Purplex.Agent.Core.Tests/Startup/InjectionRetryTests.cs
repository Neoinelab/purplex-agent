using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Startup;

public sealed class InjectionRetryTests
{
    [Theory]
    [Trait("Scenario", "LDAP-002/S-39")]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public async Task InjectAsync_Failures_RetriesOnlyAfterFiveSeconds(int failures, bool succeeds)
    {
        var results = Enumerable.Repeat(AttemptResult.Failure(AttemptSteps.OpenTarget, 5), failures)
            .Append(AttemptResult.Success).ToArray();
        var attempt = new FakeInjectionAttempt(results);
        var clock = new ManualTimeProvider();
        var log = new ListAgentLog();
        var services = new PathServices(clock, log, new StatusReasons(log));
        var keeper = new CrashMarkerKeeper(FakeCrashMarkerFile.WithValue(null), services);
        var path = new NewInjectionPath(new NewPathPorts(attempt, keeper, new ProtectionWaiter(services)), services);
        var running = path.InjectAsync(new InjectionRequest(42, @"C:\purplex-ldap.dll"), CancellationToken.None);
        for (var number = 1; number < Math.Min(failures + 1, 3); number++)
        {
            await AwaitTimerAsync(clock);
            Assert.Equal(number, attempt.Calls);
            clock.Advance(TimeSpan.FromSeconds(4));
            Assert.Equal(number, attempt.Calls);
            clock.Advance(TimeSpan.FromSeconds(1));
            await AwaitCallsAsync(attempt, number + 1);
        }

        Assert.Equal(succeeds, await running.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(Math.Min(failures + 1, 3), attempt.Calls);
        Assert.Equal(failures, log.Warnings.Count(line => line.StartsWith("DLL 주입 시도", StringComparison.Ordinal)));
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-40")]
    public void Run_PreviousTimedOutButModuleNowPresent_DoesNotOpenAgain()
    {
        var port = new RecordingLoadPort { Wait = WaitOutcome.TimedOut };
        var attempt = new LibraryLoadAttempt(port);
        var request = new InjectionRequest(42, @"C:\purplex-ldap.dll");
        Assert.Equal(AttemptSteps.WaitThread, attempt.Run(request).Step);
        port.Calls.Clear();

        var result = attempt.Run(request);

        Assert.True(result.Succeeded);
        Assert.Equal("모듈 목록 읽기", Assert.Single(port.Calls));
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-41")]
    public void Run_SecondModuleReadFails_StopsBeforeOpening()
    {
        var port = new RecordingLoadPort { Failure = AttemptSteps.CreateThread };
        var request = new InjectionRequest(42, @"C:\purplex-ldap.dll");
        var attempt = new LibraryLoadAttempt(port);
        Assert.Equal(AttemptSteps.CreateThread, attempt.Run(request).Step);
        port.Failure = AttemptSteps.ReadModules;
        port.Calls.Clear();

        var result = attempt.Run(request);

        Assert.Equal(AttemptSteps.ReadModules, result.Step);
        Assert.Equal(5, result.ErrorCode);
        Assert.Single(port.Calls);
    }

    private static async Task AwaitCallsAsync(FakeInjectionAttempt attempt, int count)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (attempt.Calls < count)
        {
            await Task.Delay(1, deadline.Token);
        }
    }

    private static async Task AwaitTimerAsync(ManualTimeProvider clock)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (clock.ActiveTimerCount == 0)
        {
            await Task.Delay(1, deadline.Token);
        }
    }
}
