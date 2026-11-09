using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

public sealed class EventBufferTests
{
    private static ReceiveBuffer FullBufferOfTen()
    {
        var buffer = new ReceiveBuffer(10);
        for (var index = 0; index < 10; index++)
        {
            Assert.True(buffer.TryAdd(LdapEvents.Search(id: index)));
        }

        return buffer;
    }

    // Scenario: LDAP-001/S-61 수신 버퍼가 차면 버리고 90% 아래에서 회복한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-61")]
    [InlineData(0, 10, true)]
    [InlineData(1, 9, true)]
    [InlineData(2, 8, false)]
    public void TryAdd_OnFullBuffer_DropsNewEventAndRecoversBelowNinetyPercent(int taken, int count, bool queueFull)
    {
        var buffer = FullBufferOfTen();

        var added = buffer.TryAdd(LdapEvents.Search(id: 99));
        for (var index = 0; index < taken; index++)
        {
            Assert.True(buffer.TryTake(out _));
        }

        Assert.False(added);
        Assert.Equal(count, buffer.Count);
        Assert.Equal(1, buffer.DroppedCount);
        Assert.Equal(queueFull, buffer.QueueFull);
    }

    // Scenario: LDAP-001/S-67 관리 버퍼의 상한을 넘으면 버리고 오류 로그를 남긴다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-67")]
    public void TryAdd_BeyondManagementLimit_DropsCountsAndLogsError()
    {
        var log = new ListAgentLog();
        var buffer = new ManagementBuffer(1024, log);
        for (var index = 0; index < 1024; index++)
        {
            Assert.True(buffer.TryAdd(LdapEvents.ConfigUpdated(index, "d", "r", 1)));
        }

        var added = buffer.TryAdd(LdapEvents.ConfigUpdated(5000, "d", "r", 1));

        Assert.False(added);
        Assert.Equal(1, buffer.DroppedCount);
        Assert.Single(log.Errors);
        Assert.Equal(1024, buffer.Count);
    }

    // Scenario: LDAP-001/S-62 메모리 큐가 차면 가장 오래된 이벤트를 버린다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-62")]
    public async Task Enqueue_OnFullQueue_DropsOldestWithoutWaiting()
    {
        var queue = new EventMemoryQueue(2);
        queue.Enqueue(LdapEvents.Normalized("a"));
        queue.Enqueue(LdapEvents.Normalized("b"));

        await Task.Run(() => queue.Enqueue(LdapEvents.Normalized("c"))).WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(["b", "c"], queue.Snapshot().Select(item => item.Source.Dn));
        Assert.Equal(1, queue.DroppedCount);
    }
}
