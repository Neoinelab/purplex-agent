using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>채널마다 둘씩 있는 새 이벤트 작업과 WAL 작업이 서로 기다리지 않고 동시에 보낸다(PIPE-001 BR-8·BR-25).</summary>
public sealed class ConcurrentSendTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    /// <summary>이름이 <paramref name="stalled"/>에 있는 이벤트의 전송은 취소될 때까지 끝내지 않는다.</summary>
    private static Func<TimeProvider, RecordingTransport> Stalling(params string[] stalled) => clock => new RecordingTransport(clock)
    {
        Behavior = async (item, _, token) =>
        {
            if (stalled.Contains(WalSamples.NameOf(item)))
            {
                await Task.Delay(Timeout.Infinite, token);
            }

            return SendResult.Sent;
        },
    };

    // Scenario: PIPE-001/S-84 한쪽 전송이 끝나지 않아도 다른 쪽은 계속 보낸다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-84")]
    [InlineData("N1", "L1", "L2")]
    [InlineData("L1", "N1", "N2")]
    public async Task Run_OneSideStalls_OtherSideKeepsSending(string stalled, string first, string second)
    {
        await using var rig = new ConsumerRig(_temp, Stalling(stalled));
        rig.Ldap.Write(WalSamples.Ldap("L1"), WalSamples.Ldap("L2"));
        rig.Enqueue(WalSamples.Ldap("N1"), WalSamples.Ldap("N2"));

        rig.Start();

        Assert.True(rig.WaitForReceived(3), "한쪽이 멈추자 다른 쪽도 멈췄습니다");
        Assert.Equal([first, second], rig.Transport.Names.Where(name => name != stalled));
        Assert.Single(rig.Transport.Names, stalled);
    }

    // Scenario: PIPE-001/S-86 한 채널의 전송이 끝나지 않아도 다른 채널은 계속 보낸다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-86")]
    [InlineData("R")]
    [InlineData("L")]
    public async Task Run_OneChannelStalls_OtherChannelKeepsSending(string stalled)
    {
        await using var rig = new ConsumerRig(_temp, Stalling($"{stalled}-new1", $"{stalled}-wal1"));
        rig.Rpc.Write(WalSamples.Rpc("R-wal1"), WalSamples.Rpc("R-wal2"));
        rig.Ldap.Write(WalSamples.Ldap("L-wal1"), WalSamples.Ldap("L-wal2"));
        rig.Enqueue(WalSamples.Rpc("R-new1"), WalSamples.Rpc("R-new2"), WalSamples.Ldap("L-new1"), WalSamples.Ldap("L-new2"));

        rig.Start();

        Assert.True(rig.WaitForReceived(6), $"{stalled} 채널이 멈추자 다른 채널도 멈췄습니다: {string.Join(", ", rig.Transport.Names)}");
        var other = stalled == "R" ? "L" : "R";
        Assert.Equal(
            [$"{other}-new1", $"{other}-new2", $"{other}-wal1", $"{other}-wal2"],
            rig.Transport.Names.Where(name => name.StartsWith(other, StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }

    // Scenario: PIPE-001/S-85 두 작업이 보내는 중에 멈춰도 두 이벤트를 모두 보관한다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-85")]
    public async Task Run_StoppedWhileBothSending_KeepsBothEvents()
    {
        await using var rig = new ConsumerRig(_temp, Stalling("N1", "L1"));
        rig.Ldap.Write(WalSamples.Ldap("L1"));
        rig.Enqueue(WalSamples.Ldap("N1"));

        rig.Start();
        Assert.True(rig.WaitForReceived(2), "두 이벤트를 동시에 보내지 않았습니다");
        await rig.StopAsync();

        // 가짜 시계가 멈춰 있어 쓰기 작업은 N1을 아직 디스크에 쓰지 않았다.
        Assert.Equal((1L, 1L), (rig.Ldap.Wal.QueuedCount, rig.Ldap.Wal.PendingCount));
        Assert.Equal((0L, 0L), (rig.Ldap.Wal.LostCount, rig.Consumer.FailedCount));
    }
}
