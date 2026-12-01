using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>시작 확인 요청 표시만 한 WAL이 진행 위치 파일을 지키는가(PIPE-001 BR-78). WalPositionTests.cs가 300줄에 가까워 나눴다.</summary>
public sealed class WalPositionCheckRequestTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string Folder => _temp.PathOf("ldap-queue");

    private string PositionPath => Path.Combine(Folder, WalPositionFile.FileName);

    // Scenario: PIPE-001/S-81 시작 확인을 요청한다고 표시만 한 WAL은 진행 위치 파일을 쓰지도 지우지도 않는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-81")]
    public async Task SaveAndStop_AfterOnlyRequestingPreviousCheck_NeverWriteOrDeletePositionFile()
    {
        // Given 이전 실행이 segment-00000001.wal에 P1을 남겼고 read-position.bin은 (세그먼트 1, 위치 16)이다.
        var segment = WalSamples.SegmentOf(1, WalSamples.Ldap("P1"));
        WalSamples.WriteSegment(Folder, 1, segment);
        var position = WalSamples.Hex("read-position.hex");
        File.WriteAllBytes(PositionPath, position);
        Assert.Equal(WalPositionFile.Build(new WalPosition(1, 16)), position);
        var stamps = File.GetLastWriteTimeUtc(PositionPath);

        await using (var rig = new WalRig(new WalRigSetup { Folder = Folder }))
        {
            // And 시작 확인 요청 표시만 하고 OpenPreviousAsync는 부르지 않는다.
            rig.Wal.RequestPreviousCheck();

            // When 이번 실행 이벤트 N1을 WAL에 쓴다.
            rig.Write(WalSamples.Ldap("N1"));
            Assert.True(File.Exists(WalSamples.SegmentPath(Folder, 2)), "N1이 segment-00000002.wal에 쓰이지 않았습니다");

            // 저장 시점 타이머는 보낸 뒤에만 걸려 그때는 못 보낸 수가 0이다. 그래서 N1이 못 보낸 채로 남은 동안 저장을 한 번 불러,
            // 저장할 거리가 있어도 쓰지 않는지를 본다. 표시가 없으면 여기서 이번 실행의 위치로 덮어쓰고, 다 보낸 뒤 그 파일을 지운다.
            rig.Wal.SavePosition();

            // And N1을 다시 보내고 1000ms 저장 시점을 지난다.
            Assert.Equal(["N1"], rig.SendAll());
            rig.Clock.Advance(TimeSpan.FromMilliseconds(1000));

            // And 서비스를 멈춘다(BR-44 5단계 진행 위치 저장 뒤 닫기).
            rig.Wal.SavePosition();
        }

        // Then read-position.bin은 한 번도 쓰이지 않아 바이트와 쓰기 시각이 처음과 같고 지워지지도 않는다.
        Assert.True(File.Exists(PositionPath), "read-position.bin이 지워졌습니다");
        Assert.Equal(position, File.ReadAllBytes(PositionPath));
        Assert.Equal(stamps, File.GetLastWriteTimeUtc(PositionPath));

        // And segment-00000001.wal은 그대로 있다.
        Assert.Equal(segment, File.ReadAllBytes(WalSamples.SegmentPath(Folder, 1)));
    }
}
