using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Tests.Runtime;

/// <summary>
/// 실제 EventWalWork가 시작 확인을 요청한 뒤에만 진행 위치를 저장하는지 본다(PIPE-001 BR-32·BR-78).
/// 시작 확인은 세그먼트 열기를 3000ms 붙잡아 끝나지 않게 하고, 그동안 이번 실행이 쓴 이벤트가 있어 저장할 거리가 있게 한다.
/// </summary>
public sealed class EventWalWorkTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    // Scenario: PIPE-001/S-73 시작 확인이 도는 동안에는 저장 시점이 오거나 서비스가 멈춰도 진행 위치 파일을 쓰지 않는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-73")]
    public async Task StartThenFinish_WhileStartupCheckRuns_KeepsPositionFileBytes()
    {
        var folder = _temp.PathOf("ldap-queue");
        var segment = WalSamples.SegmentOf(1, WalSamples.Ldap("P1"), WalSamples.Ldap("P2"), WalSamples.Ldap("P3"));
        WalSamples.WriteSegment(folder, 1, segment);
        var positionPath = Path.Combine(folder, WalPositionFile.FileName);
        var position = WalSamples.Hex("read-position.hex");
        File.WriteAllBytes(positionPath, position);
        var stamps = File.GetLastWriteTimeUtc(positionPath);
        var clock = new ManualTimeProvider();
        var log = new ListAgentLog();
        await using var ldap = new WalRig(new WalRigSetup { Folder = folder, Clock = clock, Log = log });
        await using var rpc = new WalRig(new WalRigSetup { Folder = _temp.PathOf("rpc-queue"), Channel = EventOrigin.Rpc, Clock = clock, Log = log });
        ldap.Files.ScriptedFile = WalSamples.SegmentName(1);
        ldap.Files.OpenReadDelay = TimeSpan.FromMilliseconds(3000);
        var sources = new EventConsumerSources(new EventMemoryQueue(100), ldap.Wal, rpc.Wal);
        using var work = new EventWalWork(sources, new WalShutdownSpill(sources, new WalSpillReporting(log, clock)), log);

        work.Start();
        Assert.True(WalRig.WaitUntil(() => clock.HasTimerDueIn(TimeSpan.FromMilliseconds(3000))), "시작 확인이 세그먼트를 읽기 시작하지 않았습니다");
        Assert.True(ldap.Wal.TryEnqueue(WalSamples.Ldap("N1")), "쓰기 대기열에 넣지 못했습니다");
        ldap.PumpUntil(() => ldap.Wal.PendingCount >= 1);
        await work.FinishAsync().WaitAsync(TimeSpan.FromSeconds(10));

        // 이번 실행의 N1이 못 보낸 채 남아 저장할 거리가 있는데도, 확인이 끝나지 않았으니 진행 위치 파일은 처음 바이트 그대로다.
        Assert.True(File.Exists(WalSamples.SegmentPath(folder, 2)), "N1이 segment-00000002.wal에 쓰이지 않았습니다");
        Assert.Equal(position, File.ReadAllBytes(positionPath));
        Assert.Equal(stamps, File.GetLastWriteTimeUtc(positionPath));
        Assert.Equal(segment, File.ReadAllBytes(WalSamples.SegmentPath(folder, 1)));

        // 끝난 뒤의 정리: 붙잡힌 시작 확인을 풀어 파일 손잡이를 닫게 한다.
        clock.Advance(TimeSpan.FromMilliseconds(3000));
        Assert.True(WalRig.WaitUntil(() => log.Infos.Any(line => line.StartsWith("이전 실행이 남긴 WAL을 열었습니다: LDAP", StringComparison.Ordinal))), "시작 확인이 끝나지 않았습니다");
    }
}
