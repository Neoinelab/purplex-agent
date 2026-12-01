using System.Text;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>깨진 문서·레코드·머리말을 만나도 읽을 수 있는 데부터 계속 읽는다(PIPE-001 BR-20~BR-23).</summary>
public sealed class WalReaderTests : IDisposable
{
    private const string Skipped = "WAL의 깨진 부분을 건너뛰었습니다: LDAP segment-00000001.wal 위치 ";
    private const string Dropped = "WAL에서 읽을 수 없는 이벤트를 버렸습니다: LDAP segment-00000001.wal ";

    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string Folder => _temp.PathOf("ldap-queue");

    private async Task<WalRig> OpenAsync(byte[] segment)
    {
        WalSamples.WriteSegment(Folder, 1, segment);
        var rig = new WalRig(new WalRigSetup { Folder = Folder });
        await rig.Wal.OpenPreviousAsync(CancellationToken.None);
        return rig;
    }

    private static string Broken(string kind)
    {
        var good = Encoding.UTF8.GetString(WalDocument.Write(WalSamples.Ldap("A")));
        return kind switch
        {
            "not-json" => "{\"v\":1,",
            "v2" => good.Replace("{\"v\":1,", "{\"v\":2,", StringComparison.Ordinal),
            "rpc" => good.Replace("\"channel\":\"ldap\"", "\"channel\":\"rpc\"", StringComparison.Ordinal),
            "no-message-id" => good.Replace($"\"messageId\":\"{WalSamples.IdFor("A")}\",", string.Empty, StringComparison.Ordinal),
            "no-operation" => good.Replace("\"Operation\":\"search\",", string.Empty, StringComparison.Ordinal),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    // Scenario: PIPE-001/S-06 읽을 수 없는 문서는 그 이벤트만 잃고 다음 이벤트를 읽는다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-06")]
    [InlineData("not-json", "문서 형식 오류")]
    [InlineData("v2", "모르는 문서 버전 2")]
    [InlineData("rpc", "다른 채널의 문서")]
    [InlineData("no-message-id", "문서 형식 오류")]
    [InlineData("no-operation", "문서 형식 오류")]
    public async Task Read_UnreadableDocumentThenGood_LosesFirstOnly(string kind, string cause)
    {
        var bad = WalRecords.Split(Encoding.UTF8.GetBytes(Broken(kind)), 1, 500)!;
        var segment = WalSamples.Segment(1, [.. bad, .. WalSamples.Records(WalSamples.Ldap("B"), 2)]);

        await using var rig = await OpenAsync(segment);
        var names = rig.SendAll();

        Assert.Equal(["B"], names);
        Assert.Equal(1, rig.Wal.LostCount);
        Assert.Contains(Dropped + $"({cause})", rig.Log.Warnings);
    }

    // 예시 LDAP 이벤트의 문서는 500바이트 상한에서 레코드 둘로 나뉜다. 시나리오의 "한 레코드짜리 이벤트"를 만들려고 상한을 1000으로 나눈다(BR-20: 읽는 쪽은 조각 길이 1~65,511을 받는다).
    private static byte[] OneRecord(string dn, long serial) => Assert.Single(WalSamples.Records(WalSamples.Ldap(dn), serial, 1000));

    // Scenario: PIPE-001/S-11 깨진 레코드를 건너뛰고 다음 레코드부터 읽는다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-11")]
    [InlineData("crc")]
    [InlineData("magic")]
    [InlineData("zero-length")]
    [InlineData("index")]
    public async Task Read_CorruptMiddleRecord_SkipsItAndReadsNeighbours(string damage)
    {
        var a = OneRecord("A", 1);
        var b = OneRecord("B", 2);
        var c = OneRecord("C", 3);
        var segment = WalSamples.Segment(1, a, b, c);
        var start = WalSamples.HeaderBytes + a.Length;
        switch (damage)
        {
            case "crc":
                segment[start + b.Length - 1] ^= 0xff;
                break;
            case "magic":
                segment[start] ^= 0xff;
                break;
            case "zero-length":
                segment[start + 4] = 0;
                segment[start + 5] = 0;
                break;
            default:
                segment[start + 6] = 1;
                segment[start + 7] = 0;
                break;
        }

        await using var rig = await OpenAsync(segment);
        var names = rig.SendAll();

        Assert.Equal(["A", "C"], names);
        Assert.Equal([Skipped + $"{start} ({b.Length}바이트)"], rig.Log.Warnings.Where(line => line.StartsWith("WAL의 깨진 부분을 건너뛰었습니다", StringComparison.Ordinal)));
        Assert.Equal(1, rig.Wal.LostCount);
        Assert.DoesNotContain(rig.Log.Warnings, line => line.StartsWith(Dropped, StringComparison.Ordinal));
    }

    // Scenario: PIPE-001/S-12 조각 하나가 빠지면 그 이벤트만 잃는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-12")]
    public async Task Read_MissingMiddlePiece_LosesThatEventOnly()
    {
        var a = WalSamples.Records(WalRecordTests.SizedEvent(1200), 1);
        Assert.Equal(3, a.Length);
        var segment = WalSamples.Segment(1, [a[0], a[2], .. WalSamples.Records(WalSamples.Ldap("B"), 2)]);

        await using var rig = await OpenAsync(segment);
        var names = rig.SendAll();

        Assert.Equal(["B"], names);
        Assert.Equal(1, rig.Wal.LostCount);
        Assert.Contains(Dropped + "(조각이 모자람)", rig.Log.Warnings);
    }

    // Scenario: PIPE-001/S-13 세그먼트 머리말이 다르면 정해진 대로 다룬다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-13")]
    public async Task Read_HeaderMagicReplaced_WarnsAndReadsRecordsAfterHeader()
    {
        var segment = WalSamples.SegmentOf(1, WalSamples.Ldap("A"), WalSamples.Ldap("B"));
        "XXXX"u8.CopyTo(segment);

        await using var rig = await OpenAsync(segment);
        var names = rig.SendAll();

        Assert.Equal(["A", "B"], names);
        Assert.Single(rig.Log.Warnings, line => line.StartsWith(Skipped + "0 ", StringComparison.Ordinal));
    }

    // Scenario: PIPE-001/S-13 세그먼트 머리말이 다르면 정해진 대로 다룬다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-13")]
    public async Task Read_NewerSegmentVersion_LeavesFileUnreadAndUncounted()
    {
        var segment = WalSamples.SegmentOf(1, WalSamples.Ldap("A"), WalSamples.Ldap("B"));
        segment[4] = 2;

        await using var rig = await OpenAsync(segment);
        var sendable = rig.Wal.TryPeek(out _);

        Assert.False(sendable);
        Assert.Equal(0, rig.Wal.PendingCount);
        Assert.Contains(Dropped + "(모르는 세그먼트 버전 2)", rig.Log.Warnings);
        Assert.Equal(segment, File.ReadAllBytes(Path.Combine(Folder, WalSamples.SegmentName(1))));
    }
}
