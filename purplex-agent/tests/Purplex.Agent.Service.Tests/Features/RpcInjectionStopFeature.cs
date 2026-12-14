using System.Collections.Concurrent;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

public sealed class RpcInjectionStopFeature
{
    // Scenario: RPC-002/S-76 중지 뒤 다음 주입을 시작하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-76")]
    public async Task Stop_ProcessQueryStillRunning_ReturnsAfterDeadlineWithoutPublishingCancelledScan()
    {
        // Given
        using var entered = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", ProbeIntervalSec = 1 });
        Task advancing = Task.CompletedTask;
        Task? stopping = null;
        try
        {
            await rig.StartAsync();
            Assert.True(StartPathRig.WaitUntil(() => rig.Processes.InjectionCompletedLists == 1 && rig.Clock.ActiveTimerCount > 0));
            var cache = rig.Get<InjectionProbeCache>();
            Assert.Null(cache.Latest);
            rig.Processes.Add(101, "svc101.exe", ProbeSamples.Missing());
            rig.Processes.DuringList = () =>
            {
                entered.Set();
                Assert.True(release.Wait(TimeSpan.FromSeconds(30)));
            };
            advancing = Task.Factory.StartNew(() => rig.Clock.Advance(TimeSpan.FromSeconds(1)),
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            Assert.True(entered.Wait(TimeSpan.FromSeconds(5)));
            var listsBeforeStop = rig.Processes.InjectionStartedLists;

            // When
            stopping = rig.Get<RpcInjectionHost>().StopAsync();
            Assert.True(StartPathRig.WaitUntil(() => rig.Notifications.Stops > 0));
            rig.Clock.Advance(TimeSpan.FromSeconds(15));

            // Then
            Assert.True(SpinWait.SpinUntil(() => stopping.IsCompleted, TimeSpan.FromSeconds(2)),
                "진행 중인 프로세스 조회가 끝나지 않아도 주입 작업의 종료 대기는 10초로 제한되어야 합니다");
            await stopping.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(StartPathRig.WaitUntil(() => rig.Log.Warnings.Any(line => line.Contains("10초", StringComparison.Ordinal))));
            rig.Notifications.Publish(101);
            Assert.Equal(listsBeforeStop, rig.Processes.InjectionStartedLists);
            Assert.Empty(rig.Attempt.Requests);
            Assert.Null(cache.Latest);
            release.Set();
            await advancing.WaitAsync(TimeSpan.FromSeconds(5));
            await rig.Get<InjectionProbeJob>().StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(listsBeforeStop, rig.Processes.InjectionStartedLists);
            Assert.Empty(rig.Attempt.Requests);
            Assert.Null(cache.Latest);
        }
        finally
        {
            release.Set();
            await advancing.WaitAsync(TimeSpan.FromSeconds(5));
            if (stopping is not null)
            {
                await stopping.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }
    }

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
        // FinishStop이 돌려주는 초는 종료 작업이 늦게 이어지면 늘어나므로, 10초 상한 타이머에 맞춰 직접 시계를 옮긴다.
        Assert.True(StartPathRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromSeconds(10))));
        rig.Clock.Advance(TimeSpan.FromSeconds(9));
        // Then
        Assert.False(stopping.IsCompleted);
        rig.Clock.Advance(TimeSpan.FromSeconds(1));
        await stopping.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(StartPathRig.WaitUntil(() => rig.Log.Warnings.Any(line => line.Contains("10초", StringComparison.Ordinal))));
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
