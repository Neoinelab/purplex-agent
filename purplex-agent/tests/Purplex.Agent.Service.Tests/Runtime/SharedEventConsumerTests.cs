using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Tests.Runtime;

/// <summary>
/// 공용 consumer의 중복 시작 방지(RPC-004 BR-15). 첫 전송을 멈춰 두면 consumer가 하나일 때만 두 번째 이벤트가 전송 창구에 가지 않는다.
/// 계약: <c>new SharedEventConsumer(EventConsumer)</c>, <c>StartOnce()</c>, <c>Task StopAsync()</c>.
/// </summary>
public sealed class SharedEventConsumerTests
{
    // Scenario: RPC-004/S-39 공용 consumer는 시작을 여러 번 불러도 하나만 돈다
    [Fact]
    [Trait("Scenario", "RPC-004/S-39")]
    public async Task StartOnce_CalledTwice_RunsOnlyOneConsumer()
    {
        // Given
        var transport = new FakeEventTransport { OnFirstCall = FakeEventTransport.FirstCallBehavior.BlockUntilUnblocked };
        var queue = new EventMemoryQueue(100);
        queue.Enqueue(LdapEvents.Normalized("a"));
        queue.Enqueue(LdapEvents.Normalized("b"));
        using var consumer = new SharedEventConsumer(new EventConsumer(queue, transport, new EventConsumerReporting(new ListAgentLog(), TimeProvider.System)));
        // When
        consumer.StartOnce();
        consumer.StartOnce();
        Assert.True(transport.Blocked.Wait(TimeSpan.FromSeconds(5)));
        await Task.Delay(300);
        // Then
        Assert.Single(transport.Received);
        transport.Unblock();
        await consumer.StopAsync().WaitAsync(TimeSpan.FromSeconds(10));
    }

    // Scenario: RPC-004/S-40 멈춘 공용 consumer는 다시 시작하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-004/S-40")]
    public async Task StartOnce_AfterStop_DoesNotStartAgain()
    {
        // Given
        var transport = new FakeEventTransport();
        var queue = new EventMemoryQueue(100);
        using var consumer = new SharedEventConsumer(new EventConsumer(queue, transport, new EventConsumerReporting(new ListAgentLog(), TimeProvider.System)));
        await consumer.StopAsync();
        // When
        consumer.StartOnce();
        queue.Enqueue(LdapEvents.Normalized("a"));
        await Task.Delay(300);
        // Then
        Assert.Empty(transport.Received);
    }
}
