using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>
/// 묶음 쓰기 3번 실패가 아닌 잃음은 큐 실패로 보지 않는다(HEALTH-001 BR-13 셋째 항목). 실제 EventWal로 잃음을 일으키고,
/// 잃은 수는 늘었지만 <c>ReadQueueFailures()</c>와 LDAP 큐 실패 자리는 그대로인지 본다.
/// </summary>
public sealed class QueueLossKindTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string Folder => _temp.PathOf("ldap-queue");

    // Scenario: HEALTH-001/S-21 쓰기 실패가 아닌 잃음은 큐 실패 사유를 켜지 않는다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-21")]
    [InlineData("write-queue-full")]
    [InlineData("too-big")]
    [InlineData("unreadable")]
    public async Task RunAsync_LossOtherThanFailedBatch_LeavesLdapQueueFailureOff(string loss)
    {
        await using var wal = await LoseOneAsync(loss);
        var rig = new HealthRoundRig();
        rig.Inputs = rig.DefaultInputs() with { LdapWal = wal.Wal };

        await rig.RunOnceAsync();

        Assert.True(wal.Wal.LostCount >= 1, "시험 준비가 이벤트를 잃게 하지 못했습니다");
        Assert.Equal(new QueueFailureMark(0, string.Empty), wal.Wal.ReadQueueFailures());
        Assert.Null(rig.Reason(StatusReasonSlot.LdapQueueFailure));
    }

    // Scenario: HEALTH-001/S-21 쓰기 실패가 아닌 잃음은 큐 실패 사유를 켜지 않는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-21")]
    public async Task RunAsync_LossAtShutdownSpill_LeavesLdapQueueFailureOff()
    {
        await using var consumer = new ConsumerRig(_temp);
        consumer.Ldap.Files.HoldFlush = true;
        try
        {
            consumer.Ldap.StartWriter();
            consumer.Rpc.StartWriter();
            consumer.Enqueue(WalSamples.Ldap("M1"));
            var spill = new WalShutdownSpill(consumer.Sources, new WalSpillReporting(consumer.Log, consumer.Clock));
            var run = spill.RunAsync(CancellationToken.None);
            Assert.True(WalRig.WaitUntil(() => consumer.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(5000))), "5000ms 상한 타이머가 없습니다");
            consumer.Clock.Advance(TimeSpan.FromMilliseconds(5000));
            await run.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            consumer.Ldap.Files.ReleaseFlush();
        }

        var rig = new HealthRoundRig();
        rig.Inputs = rig.DefaultInputs() with { LdapWal = consumer.Ldap.Wal };

        await rig.RunOnceAsync();

        Assert.Equal(1, consumer.Ldap.Wal.LostCount);
        Assert.Equal(0, consumer.Ldap.Wal.ReadQueueFailures().Count);
        Assert.Null(rig.Reason(StatusReasonSlot.LdapQueueFailure));
    }

    private async Task<WalRig> LoseOneAsync(string loss)
    {
        switch (loss)
        {
            case "write-queue-full":
            {
                var rig = new WalRig(new WalRigSetup { Folder = Folder, Tune = options => options with { ProducerCapacity = 1 } });
                Assert.True(rig.Wal.TryEnqueue(WalSamples.Ldap("A")));
                Assert.False(rig.Wal.TryEnqueue(WalSamples.Ldap("B")));
                return rig;
            }

            case "too-big":
            {
                // 128바이트 조각 65,535개를 넘는 문서는 쓰지 않고 잃는다(PIPE-001 BR-18).
                var rig = new WalRig(new WalRigSetup { Folder = Folder, Tune = options => options with { MaxRecordBytes = 128 } });
                rig.StartWriter();
                Assert.True(rig.Wal.TryEnqueue(WalSamples.Ldap(new string('x', 9_000_000))));
                Assert.True(WalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(20))), "20ms 뒤의 타이머가 없습니다");
                rig.Clock.Advance(TimeSpan.FromMilliseconds(20));
                Assert.True(WalRig.WaitUntil(() => rig.Wal.LostCount == 1), "너무 큰 문서를 잃지 않았습니다");
                return rig;
            }

            case "unreadable":
            {
                var bad = WalRecords.Split(Encoding.UTF8.GetBytes("{\"v\":1,"), 1, 500)!;
                WalSamples.WriteSegment(Folder, 1, WalSamples.Segment(1, [.. bad]));
                var rig = new WalRig(new WalRigSetup { Folder = Folder });
                await rig.Wal.OpenPreviousAsync(CancellationToken.None);
                rig.SendAll();
                return rig;
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(loss));
        }
    }
}
