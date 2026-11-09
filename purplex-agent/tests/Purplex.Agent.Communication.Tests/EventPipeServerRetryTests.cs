using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Communication.Tests;

public sealed class EventPipeServerRetryTests
{
    /// <summary>앞의 세 번은 만들기에 실패하고 네 번째에 성공하는 파이프 포트 대역. 만들어진 파이프는 연결을 기다리기만 한다.</summary>
    private sealed class FlakyPort : IEventPipePort
    {
        private readonly Func<Exception> _failure;
        private int _calls;

        public FlakyPort(Func<Exception> failure)
        {
            _failure = failure;
        }

        public int Calls => Volatile.Read(ref _calls);

        public IEventPipeListener Create()
        {
            if (Interlocked.Increment(ref _calls) <= 3)
            {
                throw _failure();
            }

            return new IdleListener();
        }
    }

    private sealed class IdleListener : IEventPipeListener
    {
        public Task WaitForConnectionAsync(CancellationToken cancellationToken) => Task.Delay(Timeout.Infinite, cancellationToken);

        public Task<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => Task.FromResult(0);

        public void Disconnect()
        {
        }

        public void Dispose()
        {
        }
    }

    /// <summary>만들기는 되지만 처음 세 번은 연결을 기다리다 접근 거부가 나는 포트 대역.</summary>
    private sealed class DenyingOnWaitPort : IEventPipePort
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public IEventPipeListener Create() => new WaitDenyingListener(Interlocked.Increment(ref _calls) <= 3);
    }

    private sealed class WaitDenyingListener : IEventPipeListener
    {
        private readonly bool _deny;

        public WaitDenyingListener(bool deny)
        {
            _deny = deny;
        }

        public Task WaitForConnectionAsync(CancellationToken cancellationToken) =>
            _deny ? throw new UnauthorizedAccessException("접근 거부 흉내") : Task.Delay(Timeout.Infinite, cancellationToken);

        public Task<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => Task.FromResult(0);

        public void Disconnect()
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class SilentObserver : IPipeServerObserver
    {
        public void LineReceived(ReadOnlyMemory<byte> line)
        {
        }

        public void ConnectionChanged(bool connected)
        {
        }
    }

    // Scenario: LDAP-001/S-75 파이프 만들기가 실패하면 10초마다 계속 다시 시도한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-75")]
    [InlineData(29, 3, PipeServerState.RetryWaiting)]
    [InlineData(30, 4, PipeServerState.WaitingForConnection)]
    public async Task RunAsync_CreationFailsThreeTimes_RetriesEveryTenSeconds(int elapsedSeconds, int tries, PipeServerState state)
    {
        var port = new FlakyPort(() => new IOException("파이프 만들기 실패 흉내"));
        var clock = new ManualTimeProvider();
        var server = new EventPipeServer(port, new SilentObserver(), clock);
        using var stop = new CancellationTokenSource();

        var run = server.RunAsync(stop.Token);
        Assert.True(SpinWait.SpinUntil(() => port.Calls >= 1, TimeSpan.FromSeconds(5)));
        clock.Advance(TimeSpan.FromSeconds(elapsedSeconds));
        Assert.True(SpinWait.SpinUntil(() => server.State == state, TimeSpan.FromSeconds(5)));
        await Task.Delay(100);
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(tries, port.Calls);
        Assert.Equal(tries, server.CreateAttempts);
    }

    // Scenario: LDAP-001/S-95 접근 거부로 파이프를 만들지 못해도 서버는 멈추지 않고 10초마다 다시 시도한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-95")]
    [InlineData(29, 3, PipeServerState.RetryWaiting)]
    [InlineData(30, 4, PipeServerState.WaitingForConnection)]
    public async Task RunAsync_AccessDeniedOnCreate_KeepsRetryingEveryTenSeconds(int elapsedSeconds, int tries, PipeServerState state)
    {
        var port = new FlakyPort(() => new UnauthorizedAccessException("접근 거부 흉내"));
        var clock = new ManualTimeProvider();
        var server = new EventPipeServer(port, new SilentObserver(), clock);
        using var stop = new CancellationTokenSource();

        var run = server.RunAsync(stop.Token);
        Assert.True(SpinWait.SpinUntil(() => port.Calls >= 1, TimeSpan.FromSeconds(5)));
        clock.Advance(TimeSpan.FromSeconds(elapsedSeconds));
        Assert.True(SpinWait.SpinUntil(() => server.State == state, TimeSpan.FromSeconds(5)));
        await Task.Delay(100);
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(tries, port.Calls);
        Assert.Equal(tries, server.CreateAttempts);
    }

    // Scenario: LDAP-001/S-95 접근 거부로 파이프를 만들지 못해도 서버는 멈추지 않고 10초마다 다시 시도한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-95")]
    [InlineData(29, 3, PipeServerState.RetryWaiting)]
    [InlineData(30, 4, PipeServerState.WaitingForConnection)]
    public async Task RunAsync_AccessDeniedWhileWaitingForConnection_KeepsRetryingEveryTenSeconds(int elapsedSeconds, int tries, PipeServerState state)
    {
        var port = new DenyingOnWaitPort();
        var clock = new ManualTimeProvider();
        var server = new EventPipeServer(port, new SilentObserver(), clock);
        using var stop = new CancellationTokenSource();

        var run = server.RunAsync(stop.Token);
        Assert.True(SpinWait.SpinUntil(() => port.Calls >= 1, TimeSpan.FromSeconds(5)));
        clock.Advance(TimeSpan.FromSeconds(elapsedSeconds));
        Assert.True(SpinWait.SpinUntil(() => server.State == state, TimeSpan.FromSeconds(5)));
        await Task.Delay(100);
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(tries, port.Calls);
        Assert.Equal(tries, server.CreateAttempts);
    }
}
