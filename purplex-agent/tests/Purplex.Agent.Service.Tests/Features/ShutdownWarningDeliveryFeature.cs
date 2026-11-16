using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Logging;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

public sealed class ShutdownWarningDeliveryFeature
{
    // Scenario: RPC-002/S-76 중지 뒤 다음 주입을 시작하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-76")]
    public async Task CancelAndWait_CalledAgainWhileWarningPending_KeepsOneDeliveryRequest()
    {
        // Given
        const string warning = "진행 중인 호출을 10초 넘게 기다리지 않습니다";
        using var log = new ControlledWarningLog("10초");
        var clock = new ManualTimeProvider();
        using var path = new BackgroundStartPath(clock, log);
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        path.Launch(_ => running.Task);
        var firstStop = path.CancelAndWaitAsync(warning, CancellationToken.None);
        Task advancing = Task.CompletedTask;
        Task? secondStop = null;
        try
        {
            advancing = Task.Factory.StartNew(() => clock.Advance(TimeSpan.FromSeconds(15)),
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            Assert.True(log.Entered.Wait(TimeSpan.FromSeconds(5)));
            await firstStop.WaitAsync(TimeSpan.FromSeconds(2));
            var firstDelivery = path.WarningDelivery;
            Assert.False(firstDelivery.IsCompleted);
            // When
            secondStop = path.CancelAndWaitAsync(warning, CancellationToken.None);
            clock.Advance(TimeSpan.FromSeconds(15));
            await secondStop.WaitAsync(TimeSpan.FromSeconds(2));
            // Then
            Assert.Same(firstDelivery, path.WarningDelivery);
            Assert.Equal([warning], log.Requested);
            Assert.Empty(log.Delivered);
            log.Release.Set();
            await firstDelivery.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal([warning], log.Delivered);
        }
        finally
        {
            log.Release.Set();
            running.TrySetResult();
            await advancing.WaitAsync(TimeSpan.FromSeconds(5));
            await firstStop.WaitAsync(TimeSpan.FromSeconds(5));
            if (secondStop is not null)
            {
                await secondStop.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }
    }

    // Scenario: RPC-002/S-76 중지 뒤 다음 주입을 시작하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-76")]
    public async Task WarningDelivery_LogPortThrows_PreservesFailureAfterStopHasReturned()
    {
        // Given
        const string warning = "진행 중인 호출을 10초 넘게 기다리지 않습니다";
        using var log = new ControlledWarningLog("10초") { Failure = new IOException("시험용 로그 창구 실패") };
        var clock = new ManualTimeProvider();
        var warnings = new ShutdownWarnings(log);
        using var path = new BackgroundStartPath(clock, log, warnings);
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        path.Launch(_ => running.Task);
        var stopping = path.CancelAndWaitAsync(warning, CancellationToken.None);
        Task advancing = Task.CompletedTask;
        try
        {
            // When
            advancing = Task.Factory.StartNew(() => clock.Advance(TimeSpan.FromSeconds(15)),
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            Assert.True(log.Entered.Wait(TimeSpan.FromSeconds(5)));
            await stopping.WaitAsync(TimeSpan.FromSeconds(2));
            // Then
            Assert.False(path.WarningDelivery.IsCompleted);
            Assert.Equal([warning], log.Requested);
            log.Release.Set();
            var failure = await Assert.ThrowsAsync<IOException>(async () => await path.WarningDelivery.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal("시험용 로그 창구 실패", failure.Message);
            Assert.True(path.WarningDelivery.IsFaulted);
            Assert.True(SpinWait.SpinUntil(() => warnings.Failure is not null, TimeSpan.FromSeconds(5)));
            Assert.Empty(log.Delivered);
        }
        finally
        {
            log.Release.Set();
            running.TrySetResult();
            await advancing.WaitAsync(TimeSpan.FromSeconds(5));
            await stopping.WaitAsync(TimeSpan.FromSeconds(5));
            await Assert.ThrowsAsync<IOException>(async () => await warnings.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5)));
        }
    }
}
