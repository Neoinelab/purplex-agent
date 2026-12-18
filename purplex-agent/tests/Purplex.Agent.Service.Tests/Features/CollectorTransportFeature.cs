using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Communication.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Core.Wal;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: Collector 상태와 관계없이 서비스는 시작하고 멈추며, Collector가 모두 꺼지면 포털 상태가 fail이 된다(COLL-001 BR-55, BR-67, BR-68, BR-77, BR-78).
/// 대체: 포털 WebSocket·REST(메모리 모의 포털), Collector(메모리 gRPC 호출 가짜), 시계(가짜 시계), 공유 consumer(시험이 실제 consumer를 직접 돌림).
/// </summary>
public sealed class CollectorTransportFeature : IDisposable
{
    private const string A = CollectorRig.A;
    private const string B = CollectorRig.B;
    private const string Disconnected = "Collector disconnected after 3 consecutive attempts: LDAP gRPC - ";

    private CollectorRig _rig = new();

    // Scenario: COLL-001/S-45 Collector가 모두 꺼지면 포털 상태가 fail이 된다
    [Fact]
    [Trait("Scenario", "COLL-001/S-45")]
    public async Task EveryNodeRefuses_ThreeEventsTurnHealthToFail()
    {
        // Given
        await GivenRunningServiceWithRefusingNodes(A);
        _rig.StartConsumer();
        SendThreeEventsLettingPausesPass();
        // When
        var health = _rig.AskHealth();
        // Then
        Assert.Equal("fail", PortalProbe.PayloadText(health, "status"));
        Assert.Contains(Disconnected, PortalProbe.PayloadText(health, "message"), StringComparison.Ordinal);
    }

    // Scenario: COLL-001/S-53 Collector가 꺼진 동안 이벤트 1000개는 WAL에 들어가고 실패로 세지 않으며 경고는 몇 줄뿐이다
    [Fact]
    [Trait("Scenario", "COLL-001/S-53")]
    public async Task BothNodesRefuse_ThousandEventsGoToWalWithTwoWarnings()
    {
        // Given
        _rig.Rig.Collectors.Plan = CollectorPlan.Ok(ContractSamples.ReadText("portal-rest/collectors-running.portal.json"));
        await GivenRunningServiceWithRefusingNodes(A, B);
        // When
        _rig.EnqueueLdap(1000);
        _rig.StartConsumer();
        Assert.True(_rig.WaitForQueueEmpty(), "1000건을 처리하지 못했습니다");
        var wal = _rig.Rig.Host.Host.Services.GetRequiredKeyedService<EventWal>(EventOrigin.Ldap);
        // WAL 쓰기 작업은 가짜 시계의 20ms 묶음 시간이 지나야 쓴다(PIPE-001 BR-12).
        for (var round = 0; round < 500 && wal.PendingCount < 1000; round++)
        {
            _rig.Rig.Advance(TimeSpan.FromMilliseconds(20));
        }

        // 포털 failedCount는 1초 칸마다 표본을 떠서 세므로(PORTAL-001 BR-50) 표본이 한 번 이상 지나게 시계를 옮긴다.
        _rig.Rig.AdvanceSeconds(2);
        // Then
        var health = _rig.AskHealth();
        Assert.Equal("0", PortalProbe.PayloadText(health, "failedCountHour"));
        Assert.Equal("1000", PortalProbe.PayloadText(health, "pendingQueueCount"));
        Assert.Equal(1000, wal.PendingCount);
        Assert.Equal(2, _rig.Log.Warnings.Count(line => line.StartsWith("Collector로 보내지 못했습니다: LDAP gRPC ", StringComparison.Ordinal)));
        Assert.True(_rig.Log.Warnings.Count < 20, $"경고가 너무 많습니다: {_rig.Log.Warnings.Count}줄");
    }

    // Scenario: COLL-001/S-61 서비스 조립은 Collector 전송 창구를 쓰고 시작은 Collector를 기다리지 않는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-61")]
    public async Task NodeNeverAnswers_StartFinishesAndEventIsTriedOnCollector()
    {
        // Given
        _rig.Links.Node(A).HangConnect = true;
        // When
        await _rig.Rig.StartAsync().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(_rig.WaitForLdapTargets(A), "LDAP 전송 대상이 정해지지 않았습니다");
        _rig.EnqueueLdap(1);
        _rig.StartConsumer();
        // Then
        Assert.IsType<CollectorEventTransport>(_rig.Rig.Get<IEventTransport>());
        Assert.True(PortalRig.WaitUntil(() => _rig.Links.Node(A).ConnectAttempts == 1), "A로 보내려고 하지 않았습니다");
    }

    // Scenario: COLL-001/S-62 멈출 때 열린 스트림을 5000ms 안에 닫는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-62")]
    public async Task StopWithSilentNodeAndPendingListAsk_DropsStreamsAtFiveSeconds()
    {
        // Given
        await GivenOpenStreamsToSilentNodeWhileListAskHangs();
        // When
        var stop = _rig.Rig.BeginStop();
        // Then
        Thread.Sleep(500);
        Assert.False(stop.IsCompleted, "닫기 응답을 기다리지 않고 멈췄습니다");
        _rig.Rig.Advance(TimeSpan.FromMilliseconds(5000));
        Assert.True(await Task.WhenAny(stop, Task.Delay(TimeSpan.FromSeconds(10))) == stop, "5000ms 뒤에도 멈추지 않았습니다");
        Assert.All(_rig.Links.Node(A).Streams, stream => Assert.True(stream.Released, $"{stream.Method} 스트림을 놓지 않았습니다"));
        Assert.Equal(0, _rig.FailedCount);
        Assert.DoesNotContain(_rig.Log.Warnings, line => line.StartsWith("포털에서 Collector 목록을 받지 못했습니다", StringComparison.Ordinal));
    }

    public void Dispose() => _rig.Dispose();

    private async Task GivenRunningServiceWithRefusingNodes(params string[] nodes)
    {
        foreach (var node in nodes)
        {
            _rig.Links.Node(node).RefuseConnect = true;
        }

        await _rig.Rig.StartConnectedAsync();
        Assert.True(_rig.WaitForLdapTargets(nodes), "LDAP 전송 대상이 정해지지 않았습니다");
    }

    // 쉬는 시간(1초, 2초)이 지나야 같은 노드를 다시 시도해 연속 실패가 3이 된다.
    // WAL에 들어간 이벤트도 1초마다 다시 보내므로(PIPE-001 BR-27) 시도 수는 이벤트 수보다 먼저 늘 수 있어 "적어도 count번"으로 기다린다.
    private void SendThreeEventsLettingPausesPass()
    {
        foreach (var count in new[] { 1, 2, 3 })
        {
            _rig.EnqueueLdap(1);
            Assert.True(PortalRig.WaitUntil(() => _rig.Links.Node(A).ConnectAttempts >= count), $"{count}번째 시도가 없습니다");
            _rig.Rig.AdvanceSeconds(5);
        }
    }

    private async Task GivenOpenStreamsToSilentNodeWhileListAskHangs()
    {
        _rig.Dispose();
        _rig = new CollectorRig(new CollectorRigOptions
        {
            Settings = new Dictionary<string, string> { ["LdapCollectorUrls:0"] = A, ["RpcCollectorUrls:0"] = A },
        });
        _rig.Rig.Collectors.Plan = _rig.Rig.Collectors.Plan with { Gate = new TaskCompletionSource().Task };
        await _rig.Rig.StartConnectedAsync();
        Assert.True(_rig.WaitForLdapTargets(A), "LDAP 전송 대상이 정해지지 않았습니다");
        _rig.EnqueueLdap(1);
        _rig.EnqueueRpc(1);
        _rig.StartConsumer();
        Assert.True(PortalRig.WaitUntil(() => _rig.Links.Deliveries.Count == 2), "두 이벤트가 A에 닿지 않았습니다");
        _rig.StopConsumer();
        _rig.Links.Node(A).HangClose = true;
    }
}
