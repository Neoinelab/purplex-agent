using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: RPC 시작 경로는 정해진 순서로 돌고 LDAP을 기다리지 않는다(RPC-004 BR-10, BR-11, BR-15).
/// 규칙 문서는 규칙 처리 Fake의 글자로 정한다: "SYNTAX"로 시작하면 문법 오류, 그 밖은 정상.
/// </summary>
public sealed class RpcStartOrderFeature
{
    // Scenario: RPC-004/S-08 RPC 시작 경로는 감시, 고르기, 거부 경고, 문서 쓰기, 파이프, 주기 처리 순서로 돈다
    [Fact]
    [Trait("Scenario", "RPC-004/S-08")]
    public async Task Start_RpcMode_RunsStepsInSpecOrderAndWritesBackupDocument()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        StartPathRig.WriteFile(rig.RpcRulesPath, "SYNTAX-file");
        StartPathRig.WriteFile(rig.RpcRulesPath + ".bak", "GOOD-bak");
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        // Then
        string[] expected = ["RPC 감시 시작", "RPC 규칙 파일 읽기", "RPC 거부 경고", "RPC 문서 쓰기", "RPC 파이프 시작", "RPC 주기 처리 시작", "consumer 시작"];
        Assert.Equal(expected, rig.Order.Calls);
        var backup = rig.RpcRulesPath + ".bak";
        var expectedDocument = rig.Get<RpcDocumentFactory>()
            .Create(new RuleFileContent(File.ReadAllBytes(backup), new DateTimeOffset(File.GetLastWriteTimeUtc(backup), TimeSpan.Zero)))
            .Document!;
        Assert.Equal(expectedDocument.Bytes.ToArray(), Assert.Single(rig.RpcWriter.Documents).Bytes);
    }

    // Scenario: RPC-004/S-09 서비스 시작 함수는 RPC 시작 경로를 기다리지 않는다
    [Fact]
    [Trait("Scenario", "RPC-004/S-09")]
    public async Task Start_WatchStartBlocked_ReturnsBeforeWatchIsReleased()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        rig.RpcWatch.Block = new ManualResetEventSlim(false);
        // When
        await rig.StartAsync().WaitAsync(TimeSpan.FromSeconds(10));
        // Then
        Assert.True(rig.Signal.Started.IsCompleted);
        Assert.True(StartPathRig.WaitUntil(() => rig.RpcWatch.Starts == 1));
        Assert.Equal(0, rig.RpcWriter.Calls);
    }

    // Scenario: RPC-004/S-10 Both 모드에서 한 시작 경로가 멈춰 있어도 다른 시작 경로는 끝난다
    [Fact]
    [Trait("Scenario", "RPC-004/S-10")]
    public async Task Start_LdapOffsetsBlocked_RpcPathStillFinishes()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Both" });
        rig.Offsets.Block = new ManualResetEventSlim(false);
        // When
        await rig.StartAsync();
        rig.WaitForRpcPath();
        // Then
        Assert.Equal(1, rig.RpcWriter.Calls);
        Assert.Equal(1, rig.RpcPipe.Starts);
        Assert.Equal(1, rig.Order.CountOf("RPC 주기 처리 시작"));
        Assert.Equal(0, rig.Order.CountOf("주입 시도"));
    }

    // Scenario: RPC-004/S-10 Both 모드에서 한 시작 경로가 멈춰 있어도 다른 시작 경로는 끝난다
    [Fact]
    [Trait("Scenario", "RPC-004/S-10")]
    public async Task Start_RpcWatchBlocked_LdapPathStillFinishes()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Both" });
        rig.RpcWatch.Block = new ManualResetEventSlim(false);
        // When
        await rig.StartAsync();
        rig.WaitForLdapPath();
        // Then
        Assert.Equal(1, rig.Order.CountOf("함수 위치 계산"));
        Assert.Equal(1, rig.LdapEffects.Writes);
        Assert.Equal(1, rig.Attempt.Calls);
        Assert.Equal(0, rig.RpcWriter.Calls);
    }

    // Scenario: RPC-004/S-11 LDAP 시작 경로가 멈춰 있어도 RPC 이벤트는 전송 창구에 도착한다
    [Fact]
    [Trait("Scenario", "RPC-004/S-11")]
    public async Task Start_LdapPathBlocked_RpcCallLineReachesTransport()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Both", RealLoops = true });
        rig.Offsets.Block = new ManualResetEventSlim(false);
        await rig.StartAsync();
        rig.WaitForRpcPath(timers: 1);
        // When
        rig.SendRpcLine(RpcEvents.CallLine(1234), 1234);
        rig.Tick(100);
        // Then
        Assert.True(StartPathRig.WaitUntil(() => rig.Transport.Received.Count == 1));
        Assert.Equal(513, rig.Transport.Received[0].EventNumber);
    }

    // Scenario: RPC-004/S-01 보호 모드마다 켜지는 시작 경로가 다르다
    [Fact]
    [Trait("Scenario", "RPC-004/S-01")]
    public async Task Start_BothPaths_RunsOneConsumerOnly()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Both", RealLoops = true, BlockFirstSend = true });
        await rig.StartAsync();
        rig.WaitForRpcPath(timers: 1);
        rig.WaitForLdapPath();
        // When
        rig.SendRpcLine(RpcEvents.CallLine(1234), 1234);
        rig.SendRpcLine(RpcEvents.CallLine(1234), 1234);
        rig.Tick(100);
        // Then
        Assert.True(rig.Transport.Blocked.Wait(TimeSpan.FromSeconds(10)));
        await Task.Delay(300);
        Assert.Single(rig.Transport.Received);
        rig.Transport.Unblock();
    }
}
