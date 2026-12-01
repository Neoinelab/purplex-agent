using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>시작 때 두 채널의 WAL을 확인한다(PIPE-001 BR-32).</summary>
public sealed class WalStartupTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    // Scenario: PIPE-001/S-34 시작 때 두 채널의 WAL을 확인한다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-34")]
    public async Task OpenPrevious_RpcFolderWithThreeEvents_LogsCountAndSendsThem()
    {
        WalSamples.WriteSegment(_temp.PathOf("rpc-queue"), 1, WalSamples.SegmentOf(1, WalSamples.Rpc("R1"), WalSamples.Rpc("R2"), WalSamples.Rpc("R3")));
        await using var rig = new ConsumerRig(_temp);

        await rig.Ldap.Wal.OpenPreviousAsync(CancellationToken.None);
        await rig.Rpc.Wal.OpenPreviousAsync(CancellationToken.None);
        rig.Start();

        Assert.True(rig.WaitForReceived(3));
        Assert.Equal(["R1", "R2", "R3"], rig.Transport.Names);
        Assert.Equal(["이전 실행이 남긴 WAL을 열었습니다: RPC 못 보낸 이벤트 3개"], rig.Log.Infos.Where(line => line.StartsWith("이전 실행이 남긴", StringComparison.Ordinal)));
    }

    // Scenario: PIPE-001/S-34 시작 때 두 채널의 WAL을 확인한다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-34")]
    public async Task OpenPrevious_SegmentAccessDenied_WarnsKeepsFileAndSendsNothing()
    {
        var folder = _temp.PathOf("ldap-queue");
        var bytes = WalSamples.SegmentOf(1, WalSamples.Ldap("E1"));
        WalSamples.WriteSegment(folder, 1, bytes);
        await using var rig = new WalRig(new WalRigSetup { Folder = folder });
        rig.Files.OpenReadFailure = new UnauthorizedAccessException("접근 거부");

        await rig.Wal.OpenPreviousAsync(CancellationToken.None);

        Assert.Contains($"이전 실행이 남긴 WAL을 열지 못했습니다: LDAP {folder} (UnauthorizedAccessException)", rig.Log.Warnings);
        Assert.Equal(bytes, File.ReadAllBytes(WalSamples.SegmentPath(folder, 1)));
        Assert.False(rig.Wal.TryPeek(out _));
    }

    // Scenario: PIPE-001/S-34 시작 때 두 채널의 WAL을 확인한다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-34")]
    public async Task OpenPrevious_NoFolders_LogsNothingAndCreatesNothing()
    {
        await using var rig = new ConsumerRig(_temp);

        await rig.Ldap.Wal.OpenPreviousAsync(CancellationToken.None);
        await rig.Rpc.Wal.OpenPreviousAsync(CancellationToken.None);

        Assert.Empty(rig.Log.All);
        Assert.False(Directory.Exists(rig.Ldap.Folder));
        Assert.False(Directory.Exists(rig.Rpc.Folder));
    }
}
