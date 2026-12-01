using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>다 보낸 세그먼트와 빈 WAL의 파일 지우기(PIPE-001 BR-15·BR-30·BR-31·BR-79).</summary>
public sealed class WalCleanupTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string Folder => _temp.PathOf("ldap-queue");

    // Scenario: PIPE-001/S-28 모두 보내면 세그먼트와 진행 위치 파일을 지우고 폴더는 남긴다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-28")]
    public async Task Complete_AllSent_DeletesFilesKeepsFolderAndRestartsAtSegmentOne()
    {
        WalSamples.WriteSegment(Folder, 1, WalSamples.Segment(1, [.. WalSamples.Records(WalSamples.Ldap("E1"), 1), .. WalSamples.Records(WalSamples.Ldap("E2"), 2)]));
        WalSamples.WriteSegment(Folder, 2, WalSamples.Segment(2, WalSamples.Records(WalSamples.Ldap("E3"), 3)));
        File.WriteAllBytes(Path.Combine(Folder, WalPositionFile.FileName), WalSamples.Hex("read-position.hex"));
        await using var rig = new WalRig(new WalRigSetup { Folder = Folder });
        await rig.Wal.OpenPreviousAsync(CancellationToken.None);

        var sent = rig.SendAll();

        Assert.Equal(["E1", "E2", "E3"], sent);
        Assert.True(WalRig.WaitUntil(() => rig.FileNames().Count == 0), string.Join(", ", rig.FileNames()));
        Assert.True(Directory.Exists(Folder));
        Assert.Single(rig.Log.Infos, line => line == "WAL의 이벤트를 모두 보냈습니다: LDAP");
        rig.Write(WalSamples.Ldap("E4"));
        Assert.Equal([WalSamples.SegmentName(1)], rig.FileNames());
    }

    // Scenario: PIPE-001/S-29 다 보낸 세그먼트만 지운다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-29")]
    public async Task Complete_FirstSegmentFullySent_DeletesOnlyThatSegment()
    {
        await using (var first = new WalRig(new WalRigSetup { Folder = Folder }))
        {
            first.Write(WalSamples.Ldap("E1"), WalSamples.Ldap("E2"));
        }

        await using (var second = new WalRig(new WalRigSetup { Folder = Folder }))
        {
            await second.Wal.OpenPreviousAsync(CancellationToken.None);
            second.Write(WalSamples.Ldap("E3"), WalSamples.Ldap("E4"));
        }

        await using var third = new WalRig(new WalRigSetup { Folder = Folder });
        await third.Wal.OpenPreviousAsync(CancellationToken.None);
        third.Write(WalSamples.Ldap("E5"));

        var sent = new[] { third.SendNext(), third.SendNext(), third.SendNext() }.Select(WalSamples.NameOf);

        Assert.Equal(["E1", "E2", "E3"], sent);
        Assert.True(WalRig.WaitUntil(() => !File.Exists(WalSamples.SegmentPath(Folder, 1))), "segment-00000001.wal이 남아 있습니다");
        Assert.True(File.Exists(WalSamples.SegmentPath(Folder, 2)));
        Assert.True(File.Exists(WalSamples.SegmentPath(Folder, 3)));
    }

    // Scenario: PIPE-001/S-74 시작 확인이 실패한 채널은 이번 실행의 이벤트를 모두 보내도 이번 실행이 만든 세그먼트만 지운다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-74")]
    public async Task Complete_AllOwnSentAfterPreviousOpenFailed_DeletesOnlyOwnSegment()
    {
        var segment = WalSamples.SegmentOf(1, WalSamples.Ldap("P1"), WalSamples.Ldap("P2"));
        WalSamples.WriteSegment(Folder, 1, segment);
        var positionPath = Path.Combine(Folder, WalPositionFile.FileName);
        var position = WalSamples.Hex("read-position.hex");
        File.WriteAllBytes(positionPath, position);
        await using var rig = new WalRig(new WalRigSetup { Folder = Folder });
        rig.Files.ScriptedFile = WalSamples.SegmentName(1);
        rig.Files.OpenReadFailure = new UnauthorizedAccessException("접근 거부");
        await rig.Wal.OpenPreviousAsync(CancellationToken.None);
        Assert.Contains($"이전 실행이 남긴 WAL을 열지 못했습니다: LDAP {Folder} (UnauthorizedAccessException)", rig.Log.Warnings);
        rig.Write(WalSamples.Ldap("N1"), WalSamples.Ldap("N2"));
        Assert.Equal(0, rig.Wal.QueuedCount);

        var sent = rig.SendAll();

        Assert.Equal(["N1", "N2"], sent);
        Assert.True(WalRig.WaitUntil(() => !File.Exists(WalSamples.SegmentPath(Folder, 2))), "segment-00000002.wal이 남아 있습니다");
        Assert.Equal(segment, File.ReadAllBytes(WalSamples.SegmentPath(Folder, 1)));
        Assert.Equal(position, File.ReadAllBytes(positionPath));
        Assert.DoesNotContain("WAL의 이벤트를 모두 보냈습니다: LDAP", rig.Log.Infos);
    }
}
