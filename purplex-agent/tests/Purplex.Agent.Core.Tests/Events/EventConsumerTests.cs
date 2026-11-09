using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

public sealed class EventConsumerTests
{
    private static EventMemoryQueue QueueWith(params string[] dns)
    {
        var queue = new EventMemoryQueue(100);
        foreach (var dn in dns)
        {
            queue.Enqueue(LdapEvents.Normalized(dn));
        }

        return queue;
    }

    private static bool WaitUntil(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(10));

    // Scenario: LDAP-001/S-60 이벤트가 순서대로 전송 창구에 도착한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-60")]
    public async Task RunAsync_QueuedEvents_ReachTransportInOrderWithoutFailures()
    {
        var transport = new FakeEventTransport();
        var consumer = new EventConsumer(QueueWith("a", "b", "c"), transport, new ListAgentLog());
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
    [InlineData(FakeEventTransport.FirstCallBehavior.ReturnFailure)]
    [InlineData(FakeEventTransport.FirstCallBehavior.Throw)]
    public async Task RunAsync_FirstSendFails_StillSendsNextEventAndCountsOneFailure(FakeEventTransport.FirstCallBehavior failure)
    {
        var transport = new FakeEventTransport { OnFirstCall = failure };
        var consumer = new EventConsumer(QueueWith("a", "b"), transport, new ListAgentLog());
        using var stop = new CancellationTokenSource();

        var run = consumer.RunAsync(stop.Token);
        Assert.True(WaitUntil(() => transport.Received.Count == 2));
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(["a", "b"], transport.Received.Select(item => item.Source.Dn));
        Assert.Equal(1, consumer.FailedCount);
    }

    // Scenario: LDAP-001/S-90 종료 요청을 받으면 consumer는 남은 이벤트를 기다리지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-90")]
    public async Task RunAsync_StopRequestedWhileSending_FinishesCurrentEventOnly()
    {
        var transport = new FakeEventTransport { OnFirstCall = FakeEventTransport.FirstCallBehavior.BlockUntilUnblocked };
        var consumer = new EventConsumer(QueueWith("a", "b", "c"), transport, new ListAgentLog());
        using var stop = new CancellationTokenSource();

        var run = consumer.RunAsync(stop.Token);
        Assert.True(transport.Blocked.Wait(TimeSpan.FromSeconds(10)));
        await stop.CancelAsync();
        transport.Unblock();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(["a"], transport.Received.Select(item => item.Source.Dn));
    }
}
