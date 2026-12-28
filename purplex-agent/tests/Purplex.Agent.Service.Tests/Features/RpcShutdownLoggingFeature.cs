using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

public sealed class RpcShutdownLoggingFeature
{
    // Scenario: RPC-002/S-76 중지 뒤 다음 주입을 시작하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-76")]
    public async Task Stop_OverflowWarningStillWriting_ReturnsAtDeadlineAndRejectsNewCandidates()
    {
        // Given: 동시에 처리하는 네 자리가 모두 막혀야 대기열이 찬다.
        int[] blocked = [101, 102, 103, 104];
        using var log = new ControlledWarningLog("RPC 주입 대기열");
        await using var rig = new ShutdownLoggingRig(log);
        foreach (var pid in blocked)
        {
            rig.Processes.Add(pid, $"svc{pid}.exe", ProbeSamples.Missing());
        }

        rig.Host.Start();
        Assert.True(SpinWait.SpinUntil(() => rig.Attempt.Requests.Length == blocked.Length, TimeSpan.FromSeconds(5)));
        for (var pid = 1000; pid < 2024; pid++)
        {
            rig.Notifications.Publish(pid);
        }

        var overflowing = Task.Factory.StartNew(() => rig.Notifications.Publish(3000),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        Task? stopping = null;
        Task? lateOffer = null;
        try
        {
            Assert.True(log.Entered.Wait(TimeSpan.FromSeconds(5)));
            Assert.Empty(log.Delivered);
            // When
            stopping = rig.Host.StopAsync();
            Assert.True(rig.Clock.ActiveTimerCount > 0);
            rig.Clock.Advance(TimeSpan.FromSeconds(15));
            // Then
            await stopping.WaitAsync(TimeSpan.FromSeconds(2));
            await rig.WarningDelivery.WaitAsync(TimeSpan.FromSeconds(5));
            lateOffer = Task.Factory.StartNew(() => rig.Notifications.Publish(4000),
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            await lateOffer.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal(blocked, rig.Attempt.Requests.Select(request => request.ProcessId).Order());
            Assert.Contains(log.Requested, message => message.Contains("대기열", StringComparison.Ordinal));
            log.Release.Set();
            await overflowing.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Contains(log.Delivered, message => message.Contains("대기열", StringComparison.Ordinal));
            rig.Attempt.Release.Set();
            Assert.True(rig.Attempt.Finished.Wait(TimeSpan.FromSeconds(5)));
            Assert.Equal(blocked, rig.Attempt.Requests.Select(request => request.ProcessId).Order());
        }
        finally
        {
            log.Release.Set();
            rig.Attempt.Release.Set();
            await overflowing.WaitAsync(TimeSpan.FromSeconds(5));
            if (lateOffer is not null)
            {
                await lateOffer.WaitAsync(TimeSpan.FromSeconds(5));
            }

            if (stopping is not null)
            {
                await stopping.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }
    }

    // Scenario: RPC-002/S-76 중지 뒤 다음 주입을 시작하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-76")]
    public async Task CancelAndWait_CancellationCallbackStillRunning_ReturnsAtDeadline()
    {
        // Given
        using var log = new ControlledWarningLog(null);
        using var entered = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        var clock = new ManualTimeProvider();
        using var path = new BackgroundStartPath(clock, log);
        var armed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackStateValid = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        path.Launch(async token =>
        {
            using var registration = token.Register(() =>
            {
                entered.Set();
                Assert.True(release.Wait(TimeSpan.FromSeconds(30)));
                try
                {
                    _ = token.WaitHandle;
                    callbackStateValid.TrySetResult(true);
                }
                catch (ObjectDisposedException)
                {
                    callbackStateValid.TrySetResult(false);
                }
            });
            armed.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            catch (OperationCanceledException)
            {
                // 요청한 취소를 정상 종료로 본다.
            }
            finally
            {
                finished.TrySetResult();
            }
        });
        await armed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Task? stopping = null;
        try
        {
            // When
            stopping = path.CancelAndWaitAsync("취소 콜백 종료가 10초를 넘었습니다", CancellationToken.None);
            Assert.True(entered.Wait(TimeSpan.FromSeconds(5)));
            clock.Advance(TimeSpan.FromSeconds(15));
            // Then
            await stopping.WaitAsync(TimeSpan.FromSeconds(2));
            await path.WarningDelivery.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Contains(log.Requested, message => message.Contains("10초", StringComparison.Ordinal));
            path.Dispose();
            Assert.False(callbackStateValid.Task.IsCompleted);
            release.Set();
            Assert.True(await callbackStateValid.Task.WaitAsync(TimeSpan.FromSeconds(5)));
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            release.Set();
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
            if (stopping is not null)
            {
                await stopping.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }
    }

    // Scenario: RPC-002/S-76 중지 뒤 다음 주입을 시작하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-76")]
    public async Task CancelAndWait_DeadlineWarningStillWriting_ReturnsBeforeDeliveryAndDeliversAfterRelease()
    {
        // Given
        const string warning = "진행 중인 호출을 10초 넘게 기다리지 않습니다";
        using var log = new ControlledWarningLog("10초");
        var clock = new ManualTimeProvider();
        using var path = new BackgroundStartPath(clock, log);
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
            // Then
            await stopping.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.Equal([warning], log.Requested);
            Assert.Empty(log.Delivered);
            Assert.False(path.WarningDelivery.IsCompleted);
            log.Release.Set();
            await path.WarningDelivery.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(SpinWait.SpinUntil(() => log.Delivered.Length == 1, TimeSpan.FromSeconds(5)));
            Assert.Equal([warning], log.Delivered);
        }
        finally
        {
            log.Release.Set();
            running.TrySetResult();
            await advancing.WaitAsync(TimeSpan.FromSeconds(5));
            await stopping.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}
