using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 서비스로 시작한 에이전트는 RPC 파이프 줄을 처리한다(RPC-004 BR-14~BR-16). 줄은 파이프 대신 연결 입구에 직접 넣는다.</summary>
public sealed class RpcEventFlowFeature
{
    // Scenario: RPC-004/S-19 현재 문서의 적용 보고가 오면 적용 로그가 남는다
    [Fact]
    [Trait("Scenario", "RPC-004/S-19")]
    public async Task Report_MatchingCurrentDocument_LogsApplied()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", RealLoops = true });
        await rig.StartAsync();
        rig.WaitForRpcPath(timers: 1);
        var current = rig.Get<RpcApplyTracker>().Current!;
        Assert.Equal(1UL, current.Sequence);
        var line = RpcEvents.ManagementLine("config_updated", new RpcProcess("spoolsv.exe", 1234), current);
        // When
        rig.SendRpcLine(line, 1234);
        rig.Tick(100);
        // Then
        Assert.True(StartPathRig.WaitUntil(() => rig.Log.Infos.Count(text => text == "RPC 규칙 문서를 적용했습니다 (일련번호 1, 프로세스 spoolsv.exe(1234))") == 1));
    }

    // Scenario: RPC-004/S-20 RPC call 줄은 Rpc 모드에서도 전송 창구까지 가고 최근 이벤트 파일에는 쓰이지 않는다
    [Fact]
    [Trait("Scenario", "RPC-004/S-20")]
    public async Task CallLine_RpcMode_ReachesTransportAsBlockAndWritesNoRecentEventsFile()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", RealLoops = true });
        await rig.StartAsync();
        rig.WaitForRpcPath(timers: 1);
        // When
        rig.SendRpcLine(RpcEvents.CallLine(1234), 1234);
        rig.Tick(100);
        // Then
        Assert.True(StartPathRig.WaitUntil(() => rig.Transport.Received.Count == 1));
        var item = rig.Transport.Received[0];
        Assert.Equal(513, item.EventNumber);
        Assert.Equal("block", item.Verdict);
        Assert.False(File.Exists(Path.Combine(rig.ProgramData, "recent-events.jsonl")));
    }
}
