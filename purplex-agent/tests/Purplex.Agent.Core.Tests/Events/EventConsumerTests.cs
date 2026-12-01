using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

public sealed class EventConsumerTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    /// <summary>쓰기 작업을 돌리지 않는 LDAP·RPC WAL(PIPE-001). 다시 보낼 이벤트는 LDAP 쓰기 대기열에 남는다.</summary>
    private (WalRig Ldap, WalRig Rpc) Wals(ManualTimeProvider? clock = null)
    {
        clock ??= new ManualTimeProvider();
        return (
            new WalRig(new WalRigSetup { Folder = _temp.PathOf("ldap-queue"), Clock = clock }),
            new WalRig(new WalRigSetup { Folder = _temp.PathOf("rpc-queue"), Channel = EventOrigin.Rpc, Clock = clock }));
    }

    private static EventConsumerSources Sources(EventMemoryQueue queue, (WalRig Ldap, WalRig Rpc) wals) => new(queue, wals.Ldap.Wal, wals.Rpc.Wal);

    private static EventMemoryQueue QueueWith(params string[] dns)
    {
        var queue = new EventMemoryQueue(100);
        foreach (var dn in dns)
        {
            queue.Enqueue(LdapEvents.Normalized(dn));
        }

        return queue;
    }

    private static EventConsumerReporting Reporting() => new(new ListAgentLog(), TimeProvider.System);

    private static bool WaitUntil(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(10));

    // Scenario: LDAP-001/S-60 이벤트가 순서대로 전송 창구에 도착한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-60")]
    public async Task RunAsync_QueuedEvents_ReachTransportInOrderWithoutFailures()
    {
        var transport = new FakeEventTransport();
        var consumer = new EventConsumer(QueueWith("a", "b", "c"), transport, Reporting());
        using var stop = new CancellationTokenSource();

        var run = consumer.RunAsync(stop.Token);
        Assert.True(WaitUntil(() => transport.Received.Count == 3));
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(["a", "b", "c"], transport.Received.Select(item => item.Source.Dn));
        Assert.Equal(0, consumer.FailedCount);
    }

    // Scenario: LDAP-001/S-63 전송이 실패해도 다음 이벤트로 넘어간다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-63")]
    [InlineData(FakeEventTransport.FirstCallBehavior.ReturnUnsendable, 1, 0)]
    [InlineData(FakeEventTransport.FirstCallBehavior.ReturnFailure, 0, 1)]
    [InlineData(FakeEventTransport.FirstCallBehavior.Throw, 0, 1)]
    public async Task RunAsync_FirstSendFails_StillSendsNextEventAndQueuesOnlyRetryable(FakeEventTransport.FirstCallBehavior failure, int failed, int queued)
    {
        var transport = new FakeEventTransport { OnFirstCall = failure };
        var wals = Wals();
        var consumer = new EventConsumer(Sources(QueueWith("a", "b"), wals), transport, Reporting());
        using var stop = new CancellationTokenSource();

        var run = consumer.RunAsync(stop.Token);
        Assert.True(WaitUntil(() => transport.Received.Count == 2));
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(["a", "b"], transport.Received.Select(item => item.Source.Dn));
        Assert.Equal(failed, consumer.FailedCount);
        Assert.Equal(queued, wals.Ldap.Wal.QueuedCount);
    }

    // Scenario: LDAP-001/S-90 종료 요청을 받으면 consumer는 남은 이벤트를 기다리지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-90")]
    public async Task RunAsync_StopRequestedWhileSending_FinishesCurrentEventOnly()
    {
        var transport = new FakeEventTransport { OnFirstCall = FakeEventTransport.FirstCallBehavior.BlockUntilUnblocked };
        var consumer = new EventConsumer(QueueWith("a", "b", "c"), transport, Reporting());
        using var stop = new CancellationTokenSource();

        var run = consumer.RunAsync(stop.Token);
        Assert.True(transport.Blocked.Wait(TimeSpan.FromSeconds(10)));
        await stop.CancelAsync();
        transport.Unblock();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(["a"], transport.Received.Select(item => item.Source.Dn));
    }

    // Scenario: COLL-001/S-51 consumer는 보낼 수 없는 결과만 세고 다시 보낼 수 있는 이벤트는 WAL 쓰기 대기열에 넣는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-51")]
    public async Task RunAsync_RetryableAndUnsendableResults_CountsUnsendableAndQueuesRetryable()
    {
        var queue = QueueWith("a", "b", "c", "d");
        var transport = new ScriptedEventTransport(SendResult.Sent, SendResult.Retryable("연결할 Collector가 없습니다"), SendResult.Unsendable("메시지가 상한 4194304바이트를 넘음 (4194305바이트)"), SendResult.Sent);
        var log = new ListAgentLog();
        var wals = Wals();
        var consumer = new EventConsumer(Sources(queue, wals), transport, new EventConsumerReporting(log, TimeProvider.System));
        using var stop = new CancellationTokenSource();

        var run = consumer.RunAsync(stop.Token);
        Assert.True(WaitUntil(() => transport.Calls == 4 && queue.Count == 0));
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(1, consumer.FailedCount);
        Assert.Equal(0, queue.Count);
        Assert.Equal(1, wals.Ldap.Wal.QueuedCount);
        Assert.Empty(log.Warnings);
    }

    // Scenario: COLL-001/S-52 전송 창구의 예외
    [Fact]
    [Trait("Scenario", "COLL-001/S-52")]
    public async Task RunAsync_TransportAlwaysThrows_QueuesEachAndWarnsAtMostOncePerMinute()
    {
        var clock = new ManualTimeProvider();
        var queue = new EventMemoryQueue(100);
        var transport = new ScriptedEventTransport { Failure = _ => new InvalidOperationException("가짜 예외") };
        var log = new ListAgentLog();
        var wals = Wals(clock);
        var consumer = new EventConsumer(Sources(queue, wals), transport, new EventConsumerReporting(log, clock));
        using var stop = new CancellationTokenSource();

        var run = consumer.RunAsync(stop.Token);
        foreach (var (wait, count) in new[] { (TimeSpan.Zero, 1), (TimeSpan.FromMilliseconds(1000), 2), (TimeSpan.FromMilliseconds(60000), 3) })
        {
            clock.Advance(wait);
            queue.Enqueue(LdapEvents.Normalized("x", count));
            Assert.True(WaitUntil(() => wals.Ldap.Wal.QueuedCount == count));
        }

        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(0, consumer.FailedCount);
        Assert.Equal(3, wals.Ldap.Wal.QueuedCount);
        Assert.Equal(2, log.Warnings.Count(line => line == "이벤트 전송 중 예상하지 못한 예외가 났습니다: InvalidOperationException"));
    }

    // Scenario: COLL-001/S-52 전송 창구의 예외
    [Fact]
    [Trait("Scenario", "COLL-001/S-52")]
    public async Task RunAsync_CancelledWhileStopping_CountsNothingAndDoesNotWarn()
    {
        using var stop = new CancellationTokenSource();
        var transport = new ScriptedEventTransport
        {
            Failure = token =>
            {
                stop.Cancel();
                return new OperationCanceledException(token);
            },
        };
        var log = new ListAgentLog();
        var wals = Wals();
        var consumer = new EventConsumer(Sources(QueueWith("a", "b", "c"), wals), transport, new EventConsumerReporting(log, new ManualTimeProvider()));

        await consumer.RunAsync(stop.Token).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(0, consumer.FailedCount);
        Assert.Equal(1, wals.Ldap.Wal.QueuedCount);
        Assert.Empty(log.Warnings);
    }
}
