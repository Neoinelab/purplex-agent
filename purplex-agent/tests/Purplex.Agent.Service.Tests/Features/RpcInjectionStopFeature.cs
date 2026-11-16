using System.Collections.Concurrent;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

public sealed class RpcInjectionStopFeature
{
    // Scenario: RPC-002/S-76 중지 뒤 다음 주입을 시작하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-76")]
    public async Task Stop_NativeAttemptStillRunning_ClosesDiscoveryAndNeverStartsNextAttempt()
    {
        // Given
        using var attempt = new BlockingRpcAttempt();
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", InjectionAttempt = attempt });
        rig.Processes.Add(101, "svc101.exe", ProbeSamples.Missing());
        rig.Processes.Add(102, "svc102.exe", ProbeSamples.Missing());
        await rig.StartAsync();
        Assert.True(attempt.Entered.Wait(TimeSpan.FromSeconds(5)));
        // When
        var stopping = rig.BeginStop();
        Assert.True(StartPathRig.WaitUntil(() => rig.Notifications.Stops > 0));
        rig.Notifications.Publish(102);
        var elapsed = rig.FinishStop(stopping);
        // Then
        Assert.InRange(elapsed, 0, 10);
        Assert.Contains(rig.Log.Warnings, line => line.Contains("10초", StringComparison.Ordinal));
        Assert.Equal([101], attempt.Requests.Select(request => request.ProcessId));
        attempt.Release.Set();
        Assert.True(attempt.Finished.Wait(TimeSpan.FromSeconds(5)));
        Assert.Equal([101], attempt.Requests.Select(request => request.ProcessId));
    }

    private sealed class BlockingRpcAttempt : IInjectionAttempt, IDisposable
    {
        private readonly ConcurrentQueue<InjectionRequest> _requests = new();

        public ManualResetEventSlim Entered { get; } = new(false);

        public ManualResetEventSlim Release { get; } = new(false);

        public ManualResetEventSlim Finished { get; } = new(false);

        public InjectionRequest[] Requests => _requests.ToArray();

        public ProtectionRead ReadProtection(InjectionRequest request) => ProtectionRead.No;

        public AttemptResult Run(InjectionRequest request)
        {
            _requests.Enqueue(request);
            Entered.Set();
            Assert.True(Release.Wait(TimeSpan.FromSeconds(15)));
            Finished.Set();
            return AttemptResult.Success;
        }

        public void Dispose()
        {
            Release.Set();
            Entered.Dispose();
            Release.Dispose();
            Finished.Dispose();
        }
    }
}
