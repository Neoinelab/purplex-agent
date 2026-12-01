using System.Buffers.Binary;
using System.Text;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>레코드 나누기·합치기와 세그먼트 바이트(PIPE-001 BR-17~BR-20, 4.3절).</summary>
public sealed class WalRecordTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    /// <summary>WAL 문서가 정확히 <paramref name="size"/>바이트가 되도록 검색 조건을 채운 LDAP 이벤트.</summary>
    public static NormalizedEvent SizedEvent(int size)
    {
        var bare = WalSamples.Ldap("CN=sized");
        var overhead = WalDocument.Write(bare with { Source = bare.Source with { Filter = string.Empty } }).Length;
        return bare with { Source = bare.Source with { Filter = new string('f', size - overhead) } };
    }

    private static int[] PieceLengths(IEnumerable<byte[]> records) =>
        [.. records.Select(record => (int)BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(4)))];

    // Scenario: PIPE-001/S-07 예시 문서를 세그먼트 1에 쓰면 예시 hex와 같다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-07")]
    public async Task Split_ContractDocument_MatchesSegmentHexAndReadsBack()
    {
        var document = Encoding.UTF8.GetBytes(ContractSamples.ReadText("event-wal/ldap-search-blocked.wal.json"));

        var records = WalRecords.Split(document, 1, 500)!;
        var segment = WalSamples.Segment(1, [.. records]);

        Assert.Equal(WalSamples.Hex("ldap-search-blocked.segment.hex"), segment);
        Assert.All(records, record => Assert.True(record.Length <= 500, $"레코드 {record.Length}바이트"));
        var folder = _temp.PathOf("ldap-queue");
        WalSamples.WriteSegment(folder, 1, segment);
        await using var rig = new WalRig(new WalRigSetup { Folder = folder });
        await rig.Wal.OpenPreviousAsync(CancellationToken.None);
        Assert.True(rig.Wal.TryPeek(out var item));
        Assert.Equal(document, WalDocument.Write(item.Event));
    }

    // Scenario: PIPE-001/S-08 문서 크기에 따라 레코드 수와 조각 길이가 정해진다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-08")]
    [InlineData(1, 500, new[] { 1 })]
    [InlineData(476, 500, new[] { 476 })]
    [InlineData(477, 500, new[] { 476, 1 })]
    [InlineData(1200, 500, new[] { 476, 476, 248 })]
    [InlineData(300, 128, new[] { 104, 104, 92 })]
    public void Split_DocumentSize_GivesRecordCountAndPieceLengths(int size, int maxRecordBytes, int[] pieces)
    {
        var document = Enumerable.Range(0, size).Select(index => (byte)('a' + (index % 26))).ToArray();

        var records = WalRecords.Split(document, 7, maxRecordBytes)!;

        Assert.Equal(pieces, PieceLengths(records));
        Assert.Equal(pieces.Select(piece => piece + 24), records.Select(record => record.Length));
        Assert.Equal(0xCBF43926u, WalCrc32.Compute("123456789"u8));
    }

    // Scenario: PIPE-001/S-09 레코드 상한을 줄여도 예전 레코드를 읽는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-09")]
    public async Task Read_RecordsWrittenWith500_ReadsBackWith128Setting()
    {
        var item = SizedEvent(1200);
        var document = WalDocument.Write(item);
        var folder = _temp.PathOf("ldap-queue");
        WalSamples.WriteSegment(folder, 1, WalSamples.Segment(1, [.. WalRecords.Split(document, 1, 500)!]));
        await using var rig = new WalRig(new WalRigSetup { Folder = folder, Tune = options => options with { MaxRecordBytes = 128 } });

        await rig.Wal.OpenPreviousAsync(CancellationToken.None);

        Assert.True(rig.Wal.TryPeek(out var read));
        Assert.Equal(document, WalDocument.Write(read.Event));
        Assert.DoesNotContain(rig.Log.Warnings, line => line.StartsWith("WAL의 깨진 부분을 건너뛰었습니다", StringComparison.Ordinal));
    }

    // Scenario: PIPE-001/S-10 조각 수가 65535를 넘는 문서는 쓰지 않고 잃는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-10")]
    public async Task Write_DocumentOverPieceLimit_IsLostWithTooLargeCause()
    {
        await using var rig = new WalRig(new WalRigSetup { Folder = _temp.PathOf("ldap-queue"), Tune = options => options with { MaxRecordBytes = 128 } });
        rig.StartWriter();

        Assert.True(rig.Wal.TryEnqueue(SizedEvent(6_815_641)));
        rig.PumpUntil(() => rig.Wal.LostCount == 1);
        rig.Clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Empty(WalSamples.Documents(rig.Folder));
        Assert.True(WalRig.WaitUntil(() => rig.Log.Warnings.Contains("WAL에 쓰지 못해 이벤트를 잃었습니다: LDAP 1개 (이벤트가 너무 큼)")), string.Join("\n", rig.Log.Warnings));
        Assert.Equal(65_535, WalRecords.Split(WalDocument.Write(SizedEvent(6_815_640)), 1, 128)!.Count);
    }
}
