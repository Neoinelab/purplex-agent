using System.Buffers.Binary;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>진행 위치 파일 쓰기·읽기와 재시작 이어 보내기(PIPE-001 BR-29·BR-33·BR-78, 4.4절).</summary>
public sealed class WalPositionTests : IDisposable
{
    private const string Unreadable = "WAL 진행 위치를 읽지 못해 처음부터 다시 보냅니다: LDAP ";

    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string Folder => _temp.PathOf("ldap-queue");

    private string PositionPath => Path.Combine(Folder, WalPositionFile.FileName);

    /// <summary>표시·버전은 그대로 두고 세그먼트·위치를 바꾼 뒤 CRC-32를 다시 계산한 진행 위치 파일.</summary>
    private static byte[] PositionBytes(long segment, long offset)
    {
        var bytes = WalSamples.Hex("read-position.hex");
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(8), segment);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(16), offset);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(24), WalCrc32.Compute(bytes.AsSpan(0, 24)));
        return bytes;
    }

    private byte[]? PositionFile(string kind)
    {
        var length = new FileInfo(WalSamples.SegmentPath(Folder, 1)).Length;
        var bytes = WalSamples.Hex("read-position.hex");
        switch (kind)
        {
            case "as-is":
                return bytes;
            case "crc":
                bytes[^1] ^= 0xff;
                return bytes;
            case "segment-7":
                return PositionBytes(7, 16);
            case "past-end":
                return PositionBytes(1, length + 1);
            default:
                return null;
        }
    }

    // Scenario: PIPE-001/S-14 진행 위치 파일을 쓰고 읽는다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-14")]
    [InlineData("as-is", null)]
    [InlineData("missing", null)]
    [InlineData("crc", "파일이 깨짐")]
    [InlineData("segment-7", "세그먼트 7 없음")]
    [InlineData("past-end", "위치가 파일 길이를 넘음")]
    public async Task OpenPrevious_PositionFileState_StartsAtFirstSegment(string kind, string? cause)
    {
        WalSamples.WriteSegment(Folder, 1, WalSamples.SegmentOf(1, WalSamples.Ldap("A")));
        WalSamples.WriteSegment(Folder, 2, WalSamples.SegmentOf(2, WalSamples.Ldap("B")));
        if (PositionFile(kind) is { } content)
        {
            File.WriteAllBytes(PositionPath, content);
        }

        await using var rig = new WalRig(new WalRigSetup { Folder = Folder });
        await rig.Wal.OpenPreviousAsync(CancellationToken.None);

        Assert.Equal(new WalPosition(1, 16), rig.Wal.Position);
        var warnings = rig.Log.Warnings.Where(line => line.StartsWith(Unreadable, StringComparison.Ordinal));
        Assert.Equal(cause is null ? [] : [Unreadable + $"({cause})"], warnings);
        Assert.Equal(WalSamples.Hex("read-position.hex"), WalPositionFile.Build(new WalPosition(1, 16)));
    }

    // Scenario: PIPE-001/S-30 재시작하면 저장한 진행 위치 다음부터 보낸다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-30")]
    [InlineData(1000, new[] { "E3", "E4", "E5" })]
    [InlineData(500, new[] { "E1", "E2", "E3", "E4", "E5" })]
    public async Task Restart_AfterSendingTwo_ResumesFromSavedPosition(int waitMs, string[] expected)
    {
        var events = Enumerable.Range(1, 5).Select(index => WalSamples.Ldap($"E{index}")).ToArray();
        await using (var before = new WalRig(new WalRigSetup { Folder = Folder }))
        {
            before.Write(events);
            before.SendNext();
            before.SendNext();
            before.Clock.Advance(TimeSpan.FromMilliseconds(waitMs));
            if (waitMs >= 1000)
            {
                Assert.True(WalRig.WaitUntil(() => File.Exists(PositionPath)), "1000ms 안에 진행 위치를 저장하지 않았습니다");
            }
            else
            {
                Assert.False(File.Exists(PositionPath), "1000ms 전에 진행 위치를 저장했습니다");
            }
        }

        await using var after = new WalRig(new WalRigSetup { Folder = Folder });
        await after.Wal.OpenPreviousAsync(CancellationToken.None);
        var received = new List<(string Name, string Id)>();
        while (after.Wal.TryPeek(out var item))
        {
            received.Add((WalSamples.NameOf(item.Event), item.Event.MessageId));
            after.Wal.Complete(item, SendResult.Sent);
        }

        Assert.Equal(expected, received.Select(pair => pair.Name));
        Assert.All(received, pair => Assert.Equal(WalSamples.IdFor(pair.Name), pair.Id));
    }

    /// <summary>이전 실행이 남긴 LDAP WAL: segment-00000001.wal에 P1·P2·P3, read-position.bin은 (세그먼트 1, 위치 16).</summary>
    private (byte[] Segment, byte[] Position) WritePreviousRun()
    {
        var segment = WalSamples.SegmentOf(1, WalSamples.Ldap("P1"), WalSamples.Ldap("P2"), WalSamples.Ldap("P3"));
        WalSamples.WriteSegment(Folder, 1, segment);
        var position = WalSamples.Hex("read-position.hex");
        File.WriteAllBytes(PositionPath, position);
        return (segment, position);
    }

    /// <summary>파일 열기가 정상인 새 실행이 같은 폴더를 열고 모두 보낸 것으로 처리한다. 보낸 (이름, message_id)를 돌려준다.</summary>
    private async Task<(IReadOnlyList<(string Name, string Id)> Sent, WalRig Rig)> RestartAndSendAllAsync()
    {
        var rig = new WalRig(new WalRigSetup { Folder = Folder });
        await rig.Wal.OpenPreviousAsync(CancellationToken.None);
        var sent = new List<(string Name, string Id)>();
        while (rig.Wal.TryPeek(out var item))
        {
            sent.Add((WalSamples.NameOf(item.Event), item.Event.MessageId));
            rig.Wal.Complete(item, SendResult.Sent);
        }

        return (sent, rig);
    }

    // Scenario: PIPE-001/S-72 이전 실행의 WAL을 열지 못한 실행은 진행 위치 파일을 바꾸지 않아 다음 시작이 이전 이벤트를 보낸다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-72")]
    public async Task Stop_AfterPreviousOpenFailed_KeepsPositionFileSoRestartSendsAll()
    {
        var (segment, position) = WritePreviousRun();
        await using (var rig = new ConsumerRig(_temp, clock => new RecordingTransport(clock)
        {
            Behavior = (_, _, _) => Task.FromResult(SendResult.Retryable("연결할 Collector가 없습니다")),
        }))
        {
            rig.Ldap.Files.ScriptedFile = WalSamples.SegmentName(1);
            rig.Ldap.Files.OpenReadFailure = new UnauthorizedAccessException("접근 거부");
            await rig.Ldap.Wal.OpenPreviousAsync(CancellationToken.None);
            Assert.Contains($"이전 실행이 남긴 WAL을 열지 못했습니다: LDAP {Folder} (UnauthorizedAccessException)", rig.Log.Warnings);
            var start = rig.Clock.GetUtcNow();
            rig.Enqueue(WalSamples.Ldap("N1"), WalSamples.Ldap("N2"));

            rig.Start();
            Assert.True(rig.WaitForReceived(2));
            rig.Ldap.PumpUntil(() => rig.Ldap.Wal.PendingCount >= 2);
            Assert.True(File.Exists(WalSamples.SegmentPath(Folder, 2)), "N1·N2가 segment-00000002.wal에 쓰이지 않았습니다");
            rig.Clock.Advance(start.AddMilliseconds(2000) - rig.Clock.GetUtcNow());

            // 보내기 작업을 멈춘 뒤 BR-44 5단계(진행 위치 저장)를 한다.
            await rig.StopAsync();
            rig.Ldap.Wal.SavePosition();
        }

        Assert.Equal(position, File.ReadAllBytes(PositionPath));
        Assert.Equal(segment, File.ReadAllBytes(WalSamples.SegmentPath(Folder, 1)));

        var (sent, after) = await RestartAndSendAllAsync();
        await using (after)
        {
            Assert.Contains("이전 실행이 남긴 WAL을 열었습니다: LDAP 못 보낸 이벤트 5개", after.Log.Infos);
            Assert.Equal(["P1", "P2", "P3", "N1", "N2"], sent.Select(pair => pair.Name));
            Assert.All(sent, pair => Assert.Equal(WalSamples.IdFor(pair.Name), pair.Id));
            Assert.Equal(0, after.Wal.LostCount);
        }
    }

    // Scenario: PIPE-001/S-73 시작 확인이 도는 동안에는 저장 시점이 오거나 서비스가 멈춰도 진행 위치 파일을 쓰지 않는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-73")]
    public async Task SaveAndStop_WhileStartupCheckRuns_NeverWritePositionFile()
    {
        var (segment, position) = WritePreviousRun();
        await using (var rig = new ConsumerRig(_temp, clock => new RecordingTransport(clock)
        {
            Behavior = (item, attempt, _) => Task.FromResult(attempt == 1 ? SendResult.Retryable("연결할 Collector가 없습니다") : SendResult.Sent),
        }))
        {
            rig.Ldap.Files.ScriptedFile = WalSamples.SegmentName(1);
            rig.Ldap.Files.OpenReadDelay = TimeSpan.FromMilliseconds(3000);
            var start = rig.Clock.GetUtcNow();
            var check = rig.Ldap.Wal.OpenPreviousAsync(CancellationToken.None);
            Assert.True(WalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(3000))), "시작 확인이 세그먼트를 읽기 시작하지 않았습니다");
            rig.Enqueue(WalSamples.Ldap("N1"));

            rig.Start();
            Assert.True(rig.WaitForReceived(1));
            rig.Ldap.PumpUntil(() => rig.Transport.Received.Count >= 2);
            var stamps = File.GetLastWriteTimeUtc(PositionPath);
            rig.Clock.Advance(start.AddMilliseconds(1500) - rig.Clock.GetUtcNow());

            await rig.StopAsync();
            var save = Task.Run(rig.Ldap.Wal.SavePosition);
            Assert.True(await Task.WhenAny(save, Task.Delay(TimeSpan.FromSeconds(5))) == save, "멈출 때 진행 위치 저장이 시작 확인을 기다렸습니다");
            Assert.False(check.IsCompleted, "시작 확인이 3000ms 전에 끝났습니다");

            Assert.Equal(["N1", "N1"], rig.Transport.Names);
            Assert.Equal(position, File.ReadAllBytes(PositionPath));
            Assert.Equal(stamps, File.GetLastWriteTimeUtc(PositionPath));
            Assert.Equal(segment, File.ReadAllBytes(WalSamples.SegmentPath(Folder, 1)));

            // 서비스가 끝난 뒤의 정리: 붙잡힌 시작 확인을 풀어 파일 손잡이를 닫게 한다.
            rig.Clock.Advance(TimeSpan.FromMilliseconds(1500));
            await check.WaitAsync(TimeSpan.FromSeconds(10));
        }

        var (sent, after) = await RestartAndSendAllAsync();
        await using (after)
        {
            Assert.Contains("이전 실행이 남긴 WAL을 열었습니다: LDAP 못 보낸 이벤트 3개", after.Log.Infos);
            Assert.Equal(["P1", "P2", "P3"], sent.Select(pair => pair.Name));
            Assert.Equal(0, after.Wal.LostCount);
        }
    }

    // Scenario: PIPE-001/S-73 시작 확인이 도는 동안에는 저장 시점이 오거나 서비스가 멈춰도 진행 위치 파일을 쓰지 않는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-73")]
    public async Task SaveAndStop_WhileStartupCheckRunsWithUnsentNewEvent_NeverWritePositionFile()
    {
        var (segment, position) = WritePreviousRun();
        string firstId;
        await using (var rig = new ConsumerRig(_temp, clock => new RecordingTransport(clock)
        {
            Behavior = (_, _, _) => Task.FromResult(SendResult.Retryable("연결할 Collector가 없습니다")),
        }))
        {
            rig.Ldap.Files.ScriptedFile = WalSamples.SegmentName(1);
            rig.Ldap.Files.OpenReadDelay = TimeSpan.FromMilliseconds(3000);
            var start = rig.Clock.GetUtcNow();
            var check = rig.Ldap.Wal.OpenPreviousAsync(CancellationToken.None);
            Assert.True(WalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(3000))), "시작 확인이 세그먼트를 읽기 시작하지 않았습니다");
            rig.Enqueue(WalSamples.Ldap("N1"));

            rig.Start();
            Assert.True(rig.WaitForReceived(1));
            rig.Ldap.PumpUntil(() => rig.Ldap.Wal.PendingCount >= 1);
            Assert.True(File.Exists(WalSamples.SegmentPath(Folder, 2)), "N1이 segment-00000002.wal에 쓰이지 않았습니다");
            var stamps = File.GetLastWriteTimeUtc(PositionPath);
            rig.Clock.Advance(start.AddMilliseconds(1500) - rig.Clock.GetUtcNow());

            await rig.StopAsync();
            var save = Task.Run(rig.Ldap.Wal.SavePosition);
            Assert.True(await Task.WhenAny(save, Task.Delay(TimeSpan.FromSeconds(5))) == save, "멈출 때 진행 위치 저장이 시작 확인을 기다렸습니다");
            Assert.False(check.IsCompleted, "시작 확인이 3000ms 전에 끝났습니다");

            // 이번 실행의 못 보낸 수가 1이라 저장할 거리가 있는데도 진행 위치 파일은 처음 바이트 그대로여야 한다.
            Assert.Equal(1, rig.Ldap.Wal.PendingCount);
            Assert.All(rig.Transport.Names, name => Assert.Equal("N1", name));
            firstId = rig.Transport.Received[0].MessageId;
            Assert.Equal(position, File.ReadAllBytes(PositionPath));
            Assert.Equal(stamps, File.GetLastWriteTimeUtc(PositionPath));
            Assert.Equal(segment, File.ReadAllBytes(WalSamples.SegmentPath(Folder, 1)));

            // 서비스가 끝난 뒤의 정리: 붙잡힌 시작 확인을 풀어 파일 손잡이를 닫게 한다.
            rig.Clock.Advance(TimeSpan.FromMilliseconds(1500));
            await check.WaitAsync(TimeSpan.FromSeconds(10));
        }

        var (sent, after) = await RestartAndSendAllAsync();
        await using (after)
        {
            Assert.Contains("이전 실행이 남긴 WAL을 열었습니다: LDAP 못 보낸 이벤트 4개", after.Log.Infos);
            Assert.Equal(["P1", "P2", "P3", "N1"], sent.Select(pair => pair.Name));
            Assert.All(sent, pair => Assert.Equal(WalSamples.IdFor(pair.Name), pair.Id));
            Assert.Equal(firstId, sent[^1].Id);
            Assert.Equal(0, after.Wal.LostCount);
        }
    }
}
