using System.Collections.Concurrent;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Injection.Processes;

namespace Purplex.Agent.Injection.Tests.Features;

public sealed class ProcessNotificationFeature
{
    // Scenario: RPC-002/S-75 잘못된 알림을 버리고 WMI 구독을 복구한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-75")]
    public async Task Start_RegistrationAndSubscriptionFail_RetriesEveryTenSecondsAndFiltersInvalidPid()
    {
        // Given
        var clock = new ManualTimeProvider();
        var log = new ListAgentLog();
        var first = new ScriptedWatchSubscription(
            new ProcessEntry(0, "invalid.exe"), new ProcessEntry(-1, "invalid.exe"), new ProcessEntry(101, "svc101.exe"),
            new IOException("비밀 경로"));
        var second = new ScriptedWatchSubscription(new ProcessEntry(202, "svc202.exe"));
        var port = new ScriptedWatchPort(first, second);
        using var source = new WindowsProcessCreationSource(port, clock, log);
        var sink = new RecordingCandidateSink();
        // When
        var registered = await source.StartAsync(sink, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        Until(() => clock.ActiveTimerCount > 0);
        clock.Advance(TimeSpan.FromSeconds(9));
        // Then
        Assert.False(registered);
        Assert.Equal(1, port.OpenCalls);
        clock.Advance(TimeSpan.FromSeconds(1));
        Until(() => port.OpenCalls == 2 && first.Disposed && clock.ActiveTimerCount > 0);
        Assert.Equal([101], sink.Entries.Select(entry => entry.ProcessId));
        var advancing = Task.Run(() => clock.Advance(TimeSpan.FromSeconds(10)));
        Until(() => port.OpenCalls == 3 && sink.Entries.Length == 2);
        Assert.Equal([101, 202], sink.Entries.Select(entry => entry.ProcessId));
        Assert.DoesNotContain(log.Warnings, line => line.Contains("비밀 경로", StringComparison.Ordinal));
        await source.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
        await advancing.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(second.Disposed);
        Assert.False(await source.StartAsync(sink, CancellationToken.None));
    }

    // Scenario: RPC-002/S-75 잘못된 알림을 버리고 WMI 구독을 복구한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-75")]
    public async Task Receive_OneNotificationCannotBeRead_KeepsSubscriptionAndBoundsWarnings()
    {
        // Given
        var clock = new ManualTimeProvider();
        var log = new ListAgentLog();
        var subscription = new ScriptedWatchSubscription(
            new ProcessNotificationReadException("대상 정보", unchecked((int)0x80004005)),
            new ProcessNotificationReadException("대상 정보", unchecked((int)0x80004005)),
            new ProcessEntry(101, "svc101.exe"));
        var port = new ScriptedWatchPort(subscription) { FailFirstOpen = false };
        using var source = new WindowsProcessCreationSource(port, clock, log);
        var sink = new RecordingCandidateSink();
        // When
        Assert.True(await source.StartAsync(sink, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5)));
        Until(() => sink.Entries.Length == 1);
        // Then
        Assert.Equal(1, port.OpenCalls);
        Assert.False(subscription.Disposed);
        Assert.Equal(101, Assert.Single(sink.Entries).ProcessId);
        Assert.Single(log.Warnings);
        clock.Advance(TimeSpan.FromSeconds(59));
        subscription.Add(new ProcessNotificationReadException("프로세스 번호", unchecked((int)0x80004005)));
        subscription.Add(new ProcessEntry(202, "svc202.exe"));
        Until(() => sink.Entries.Length == 2);
        Assert.Single(log.Warnings);
        clock.Advance(TimeSpan.FromSeconds(1));
        subscription.Add(new ProcessNotificationReadException("프로세스 이름", unchecked((int)0x80004005)));
        subscription.Add(new ProcessEntry(303, "svc303.exe"));
        Until(() => sink.Entries.Length == 3);
        Assert.Equal(2, log.Warnings.Count);
        Assert.Equal([101, 202, 303], sink.Entries.Select(entry => entry.ProcessId));
        Assert.Equal(1, port.OpenCalls);
        await source.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(subscription.Disposed);
    }

    private static void Until(Func<bool> condition) => Assert.True(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(5)));

    private sealed class RecordingCandidateSink : IProcessCandidateSink
    {
        private readonly ConcurrentQueue<ProcessEntry> _entries = new();

        public ProcessEntry[] Entries => _entries.ToArray();

        public void Offer(ProcessEntry entry) => _entries.Enqueue(entry);
    }

    private sealed class ScriptedWatchPort(params IProcessWatchSubscription[] subscriptions) : IProcessWatchPort
    {
        private readonly Queue<IProcessWatchSubscription> _subscriptions = new(subscriptions);
        private int _opens;

        public int OpenCalls => Volatile.Read(ref _opens);

        public bool FailFirstOpen { get; init; } = true;

        public IProcessWatchSubscription Open()
        {
            if (Interlocked.Increment(ref _opens) == 1 && FailFirstOpen)
            {
                throw new IOException("등록 실패");
            }

            return _subscriptions.Dequeue();
        }
    }

    private sealed class ScriptedWatchSubscription(params object[] script) : IProcessWatchSubscription
    {
        private readonly ConcurrentQueue<object> _script = new(script);
        private int _disposed;

        public bool Disposed => Volatile.Read(ref _disposed) != 0;

        public void Add(object entry) => _script.Enqueue(entry);

        public ProcessEntry? Receive(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_script.TryDequeue(out var item))
            {
                cancellationToken.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(50));
                cancellationToken.ThrowIfCancellationRequested();
                return null;
            }

            return item switch
            {
                Exception exception => throw exception,
                ProcessEntry entry => entry,
                _ => throw new InvalidOperationException("시험 입력이 올바르지 않습니다"),
            };
        }

        public void Dispose() => Interlocked.Exchange(ref _disposed, 1);
    }
}
