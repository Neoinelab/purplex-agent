using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

public sealed class ReceiveBufferLogTests
{
    private const string FullWarning = "이벤트 수신 버퍼가 가득 차 새 이벤트를 버립니다 (상한 2개)";
    private const string RecoveredInfo = "이벤트 수신 버퍼가 다시 이벤트를 받습니다 (가득 찬 동안 버린 이벤트 2개)";

    private static void AddFour(ReceiveBuffer buffer)
    {
        for (var index = 0; index < 4; index++)
        {
            buffer.TryAdd(LdapEvents.Search(id: index));
        }
    }

    private static void TakeUntilRecovered(ReceiveBuffer buffer)
    {
        while (buffer.QueueFull)
        {
            Assert.True(buffer.TryTake(out _));
        }
    }

    // Scenario: LDAP-001/S-100 수신 버퍼가 가득 차면 경고 로그를 한 번만 남긴다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-100")]
    public void TryAdd_BeyondCapacity_LogsFullWarningOnce()
    {
        var log = new ListAgentLog();
        var buffer = new ReceiveBuffer(2, log);

        AddFour(buffer);

        Assert.Equal([FullWarning], log.Warnings);
    }

    // Scenario: LDAP-001/S-101 가득 참이 풀리면 버린 수와 함께 정보 로그를 한 번 남긴다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-101")]
    public void TryTake_WhenFullStateClears_LogsRecoveryOnceWithDroppedCount()
    {
        var log = new ListAgentLog();
        var buffer = new ReceiveBuffer(2, log);
        AddFour(buffer);

        TakeUntilRecovered(buffer);

        Assert.Equal([RecoveredInfo], log.Infos);
    }

    // Scenario: LDAP-001/S-102 가득 참이 풀린 뒤 다시 가득 차면 경고 로그를 다시 남긴다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-102")]
    public void TryAdd_OverflowingAgainAfterRecovery_LogsNewWarning()
    {
        var log = new ListAgentLog();
        var buffer = new ReceiveBuffer(2, log);
        AddFour(buffer);
        TakeUntilRecovered(buffer);

        buffer.TryAdd(LdapEvents.Search(id: 10));
        buffer.TryAdd(LdapEvents.Search(id: 11));
        buffer.TryAdd(LdapEvents.Search(id: 12));

        Assert.Equal([FullWarning, FullWarning], log.Warnings);
    }
}
