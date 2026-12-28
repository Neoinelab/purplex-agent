using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>메모리 큐와 WAL을 함께 보내고, 결과에 따라 진행 위치와 잃은 수가 바뀐다(PIPE-001 BR-3·BR-25~BR-28·BR-80).</summary>
public sealed class WalResendTests : IDisposable
{
    private const string Retryable = "연결할 Collector가 없습니다";

    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    // Scenario: PIPE-001/S-02 WAL에서 다시 보낼 때 보관한 message_id와 그때의 agent_ip를 쓴다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-02")]
    public async Task Run_WalEvent_SendsStoredMessageIdWithCurrentAgentIp()
    {
        var sent = new List<NormalizedEvent>();
        await using var rig = new ConsumerRig(_temp, clock => new RecordingTransport(clock)
        {
            Behavior = (item, _, _) =>
            {
                lock (sent)
                {
                    sent.Add(item);
                }

                return Task.FromResult(SendResult.Sent);
            },
        });
        rig.Ldap.Write(WalSamples.Ldap("L1", WalSamples.MessageId));

        rig.Start();
        Assert.True(rig.WaitForReceived(1));
        // 전송 창구는 받은 목록에 먼저 넣고 나서 sent를 채우므로 sent가 찰 때까지 잠금 안에서 기다리고 읽는다.
        Assert.True(WalRig.WaitUntil(() => { lock (sent) { return sent.Count >= 1; } }), "보낸 이벤트가 기록되지 않았습니다");
        NormalizedEvent first;
        lock (sent)
        {
            first = sent[0];
        }

        var message = new CollectorMessageBuilder("10.0.70.6").Build(first);

        Assert.Equal(WalSamples.MessageId, rig.Transport.Received[0].MessageId);
        Assert.Equal(WalSamples.MessageId, message.Text(1));
        Assert.Equal("10.0.70.6", message.Text(3));
    }

    // Scenario: PIPE-001/S-25 새 이벤트와 WAL 이벤트를 모두 보낸다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-25")]
    public async Task Run_MemoryAndTwoWals_SendsAllInOrderPerSource()
    {
        await using var rig = new ConsumerRig(_temp);
        rig.Ldap.Write(WalSamples.Ldap("L1"), WalSamples.Ldap("L2"));
        rig.Rpc.Write(WalSamples.Rpc("R1"), WalSamples.Rpc("R2"));
        rig.Enqueue(WalSamples.Ldap("N1"), WalSamples.Ldap("N2"), WalSamples.Ldap("N3"));

        rig.Start();
        Assert.True(rig.WaitForReceived(7));

        Assert.Equal(["N1", "N2", "N3"], rig.Transport.Names.Where(name => name.StartsWith('N')));
        Assert.Equal(["L1", "L2"], rig.Transport.Names.Where(name => name.StartsWith('L')));
        Assert.Equal(["R1", "R2"], rig.Transport.Names.Where(name => name.StartsWith('R')));
        Assert.True(WalRig.WaitUntil(() => rig.Ldap.Wal.PendingCount == 0 && rig.Rpc.Wal.PendingCount == 0), "보낸 WAL 이벤트가 남아 있습니다");
    }

    // Scenario: PIPE-001/S-26 다시 보내기에 실패하면 진행 위치를 그대로 두고 1000ms 쉰 뒤 같은 이벤트부터 보낸다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-26")]
    public async Task Run_WalSendRetryable_RestsOneSecondThenResendsSameEvent()
    {
        await using var rig = new ConsumerRig(_temp, clock => new RecordingTransport(clock)
        {
            Behavior = (item, attempt, _) => Task.FromResult(WalSamples.NameOf(item) == "L1" && attempt == 1 ? SendResult.Retryable(Retryable) : SendResult.Sent),
        });
        rig.Ldap.Write(WalSamples.Ldap("L1"), WalSamples.Ldap("L2"));
        var flushes = rig.Ldap.Files.FlushTimes.Count;
        var start = rig.Clock.GetUtcNow();

        rig.Start();
        Assert.True(rig.WaitForReceived(1));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(999));
        var quiet = !SpinWait.SpinUntil(() => rig.Transport.Received.Count > 1, TimeSpan.FromMilliseconds(300));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(rig.WaitForReceived(3));

        Assert.True(quiet, "999ms 안에 WAL 이벤트를 다시 보냈습니다");
        Assert.Equal(["L1", "L1", "L2"], rig.Transport.Names);
        Assert.Equal([0, 1000, 1000], rig.Transport.Received.Select(entry => (int)(entry.At - start).TotalMilliseconds));
        Assert.Equal(flushes, rig.Ldap.Files.FlushTimes.Count);
        Assert.Equal((0L, 0L), (rig.Ldap.Wal.PendingCount, rig.Ldap.Wal.LostCount));
    }

    // Scenario: PIPE-001/S-27 다시 보내기의 결과에 따라 진행 위치와 잃은 수가 바뀐다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-27")]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task Run_FirstWalResult_MovesOnAndCountsLossOnlyWhenUnsendable(bool unsendable, int lost)
    {
        var first = unsendable ? SendResult.Unsendable("메시지가 상한 4194304바이트를 넘음 (5000000바이트)") : SendResult.Sent;
        await using var rig = new ConsumerRig(_temp, clock => new RecordingTransport(clock)
        {
            Behavior = (item, _, _) => Task.FromResult(WalSamples.NameOf(item) == "L1" ? first : SendResult.Sent),
        });
        rig.Ldap.Write(WalSamples.Ldap("L1"), WalSamples.Ldap("L2"));
        var start = rig.Clock.GetUtcNow();

        rig.Start();
        Assert.True(rig.WaitForReceived(2));

        Assert.Equal(["L1", "L2"], rig.Transport.Names);
        Assert.Equal(start, rig.Transport.Received[1].At);
        Assert.True(WalRig.WaitUntil(() => rig.Ldap.Wal.PendingCount == 0));
        Assert.Equal(lost, rig.Ldap.Wal.LostCount);
    }

    /// <summary>
    /// LDAP WAL의 세그먼트(번호 <paramref name="number"/>)에 E1·E2를 둔다. 2면 이전 실행의 빈 segment-00000001.wal이 있는 폴더에
    /// 이번 실행이 쓰고, 1이면 이전 실행이 남긴 것을 시작 확인에서 연다. 두 경우 모두 시작 확인은 성공으로 끝난다.
    /// </summary>
    private static async Task PrepareSegmentAsync(ConsumerRig rig, int number)
    {
        if (number == 2)
        {
            WalSamples.WriteSegment(rig.Ldap.Folder, 1, WalSamples.Segment(1));
            rig.Ldap.Write(WalSamples.Ldap("E1"), WalSamples.Ldap("E2"));
        }
        else
        {
            WalSamples.WriteSegment(rig.Ldap.Folder, 1, WalSamples.SegmentOf(1, WalSamples.Ldap("E1"), WalSamples.Ldap("E2")));
        }

        await rig.Ldap.Wal.OpenPreviousAsync(CancellationToken.None);
        Assert.True(File.Exists(WalSamples.SegmentPath(rig.Ldap.Folder, number)), $"{WalSamples.SegmentName(number)}이 없습니다");
        Assert.Equal(2, rig.Ldap.Wal.PendingCount);
    }

    // Scenario: PIPE-001/S-75 실행 중 세그먼트를 읽지 못하면 잃음으로 세지 않고 1000ms 뒤 같은 위치부터 다시 읽는다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-75")]
    [InlineData(2)]
    [InlineData(1)]
    public async Task Run_SegmentReadThrows_WarnsL520KeepsCountsAndRereadsAfterOneSecond(int number)
    {
        await using var rig = new ConsumerRig(_temp);
        await PrepareSegmentAsync(rig, number);
        var name = WalSamples.SegmentName(number);
        var position = rig.Ldap.Wal.Position;
        rig.Ldap.Files.FailReads = 1;
        rig.Enqueue(WalSamples.Ldap("M1"));
        var start = rig.Clock.GetUtcNow();

        rig.Start();
        Assert.True(rig.WaitForReceived(1));
        Assert.True(
            WalRig.WaitUntil(() => rig.Log.Warnings.Any(line => line.StartsWith("WAL을 읽지 못해", StringComparison.Ordinal) || line.StartsWith("이전 실행이 남긴 WAL을 열지 못했습니다", StringComparison.Ordinal))),
            "읽기 실패 경고가 남지 않았습니다");

        Assert.Equal(["M1"], rig.Transport.Names);
        Assert.Equal(start, rig.Transport.Received[0].At);
        Assert.Equal([$"WAL을 읽지 못해 잠시 뒤 다시 읽습니다: LDAP {name} (IOException)"], rig.Log.Warnings.Where(line => line.StartsWith("WAL을 읽지 못해", StringComparison.Ordinal)));
        Assert.DoesNotContain(rig.Log.Warnings, line => line.StartsWith("이전 실행이 남긴 WAL을 열지 못했습니다", StringComparison.Ordinal));
        Assert.Equal((0L, 2L), (rig.Ldap.Wal.LostCount, rig.Ldap.Wal.PendingCount));

        rig.Clock.Advance(TimeSpan.FromMilliseconds(999));
        var quiet = !SpinWait.SpinUntil(() => rig.Transport.Received.Count > 1, TimeSpan.FromMilliseconds(300));
        Assert.True(quiet, "999ms 안에 WAL을 다시 읽어 보냈습니다");
        Assert.Equal((0L, 2L), (rig.Ldap.Wal.LostCount, rig.Ldap.Wal.PendingCount));
        Assert.Equal(position, rig.Ldap.Wal.Position);
        Assert.True(File.Exists(WalSamples.SegmentPath(rig.Ldap.Folder, number)), $"{name}이 지워졌습니다");

        rig.Clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(rig.WaitForReceived(3));

        Assert.Equal(["M1", "E1", "E2"], rig.Transport.Names);
        Assert.Equal([1000, 1000], rig.Transport.Received.Skip(1).Select(entry => (int)(entry.At - start).TotalMilliseconds));
        Assert.Equal(0, rig.Ldap.Wal.LostCount);
    }

    // Scenario: PIPE-001/S-79 잃음으로 센 이벤트는 바로 뒤 읽기가 실패해 다시 읽어도 한 번만 센다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-79")]
    public async Task TryPeek_ReadThrowsRightAfterCountingBrokenEvent_CountsThatEventOnceAfterReread()
    {
        await using var rig = new WalRig(new WalRigSetup { Folder = _temp.PathOf("ldap-queue") });
        rig.Write(WalSamples.Ldap("A"), WalSamples.Ldap("B"));
        var path = WalSamples.SegmentPath(rig.Folder, 1);
        var bytes = File.ReadAllBytes(path);
        var ends = RecordEnds(bytes);
        Assert.Equal(4, ends.Count);

        // 이번 실행의 세그먼트에서 A의 둘째 조각 CRC를 깨뜨린다. 읽는 쪽은 B의 첫 조각을 만날 때 A를 잃음으로 센다(BR-21).
        bytes[ends[1] - 1] ^= 0xff;
        File.WriteAllBytes(path, bytes);
        // 한 바이트씩 읽게 해 B의 둘째 조각을 읽는 읽기가 A를 센 뒤에 따로 일어나게 하고, 그 읽기만 실패시킨다.
        rig.Files.MaxReadBytes = 1;
        rig.Files.FailReadsFrom = ends[2];
        rig.Files.FailReads = 1;

        Assert.False(rig.Wal.TryPeek(out _));
        Assert.Equal(["WAL을 읽지 못해 잠시 뒤 다시 읽습니다: LDAP segment-00000001.wal (IOException)"], rig.Log.Warnings.Where(line => line.StartsWith("WAL을 읽지 못해", StringComparison.Ordinal)));
        Assert.Equal((1L, 1L), (rig.Wal.LostCount, rig.Wal.PendingCount));

        rig.Clock.Advance(TimeSpan.FromMilliseconds(1000));
        Assert.True(WalRig.WaitUntil(() => rig.Wal.TryPeek(out _)), "1000ms 뒤 다시 읽지 않았습니다");
        Assert.Equal(["B"], rig.SendAll());

        // 다시 읽어도 A는 이미 센 이벤트다. 잃은 수와 L507은 한 번만이다(BR-40·BR-80).
        Assert.Equal((1L, 0L), (rig.Wal.LostCount, rig.Wal.PendingCount));
        Assert.Equal(["WAL에서 읽을 수 없는 이벤트를 버렸습니다: LDAP segment-00000001.wal (조각이 모자람)"], rig.Log.Warnings.Where(line => line.StartsWith("WAL에서 읽을 수 없는", StringComparison.Ordinal)));
    }

    /// <summary>세그먼트 바이트에서 레코드마다 끝 위치를 스펙 4.2절 표대로 구한다(머리말 24바이트 + 조각 길이).</summary>
    private static List<int> RecordEnds(byte[] segment)
    {
        var ends = new List<int>();
        for (var offset = WalSamples.HeaderBytes; offset + 24 <= segment.Length;)
        {
            offset += 24 + System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(segment.AsSpan(offset + 4));
            ends.Add(offset);
        }

        return ends;
    }
}
