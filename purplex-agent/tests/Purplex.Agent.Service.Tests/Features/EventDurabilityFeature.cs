using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;
using Purplex.Agent.Infrastructure.Wal;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 보내지 못한 이벤트만 디스크에 남기고, 서비스를 다시 시작해도 이어서 보낸다(PIPE-001 BR-11·BR-32·BR-44~BR-46).
/// 대체: 포털(메모리 모의), Collector 전송 창구(가짜 또는 메모리 gRPC 가짜), 시계(가짜 시계), WAL 폴더(임시 폴더), 공유 consumer(시험이 실제 consumer를 직접 돌림).
/// 기대하는 조립: 서비스 모드이면 EventWal과 IWalFolder가 키 EventOrigin.Ldap·Rpc로 등록되고, 시험이 같은 키로 IWalFolder를 덮어쓸 수 있다.
/// </summary>
public sealed class EventDurabilityFeature : IDisposable
{
    private const string Moved = "멈추며 메모리 큐의 이벤트를 WAL에 옮겼습니다: 3개";

    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string LdapFolder => _temp.PathOf("ldap-queue");

    private string RpcFolder => _temp.PathOf("rpc-queue");

    private Dictionary<string, string> QueueSettings() => new() { ["QueueDirectory"] = LdapFolder, ["RpcQueueDirectory"] = RpcFolder };

    private static (Task Run, CancellationTokenSource Stop) RunConsumer(PortalRig rig)
    {
        var stop = new CancellationTokenSource();
        return (rig.Get<EventConsumer>().RunAsync(stop.Token), stop);
    }

    /// <summary>멈춤을 시작하고 끝날 때까지 1초씩 시계를 옮긴다.</summary>
    private static void StopFully(PortalRig rig)
    {
        var stop = rig.BeginStop();
        for (var second = 0; second < 60 && !stop.IsCompleted; second++)
        {
            rig.AdvanceSeconds(1);
        }

        Assert.True(stop.Wait(TimeSpan.FromSeconds(10)), "서비스가 멈추지 않았습니다");
    }

    private static string AskHealth(PortalRig rig, string field)
    {
        var connection = rig.Portal.Latest!;
        var before = connection.Sent.Count(text => PortalProbe.Type(text) == "health");
        connection.Inject("""{"messageType":"health"}""");
        Assert.True(PortalRig.WaitUntil(() => connection.Sent.Count(text => PortalProbe.Type(text) == "health") > before), "health 응답이 오지 않았습니다");
        return PortalProbe.PayloadText(connection.Sent.Last(text => PortalProbe.Type(text) == "health"), field);
    }

    // Scenario: PIPE-001/S-15 Collector가 정상이면 WAL 폴더도 만들지 않는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-15")]
    public async Task HealthyCollector_ThousandEvents_NoWalFolderAndNoFailures()
    {
        // Given
        var transport = new FakeEventTransport();
        using var rig = new PortalRig(new PortalRigOptions { Settings = QueueSettings(), Transport = transport, Mode = "Both" });
        await rig.StartConnectedAsync();
        var (run, stop) = RunConsumer(rig);
        // When
        PortalLossDriver.EnqueueLdap(rig, 500);
        PortalLossDriver.EnqueueRpc(rig, 500);
        Assert.True(PortalRig.WaitUntil(() => transport.Received.Count == 1000), "1000건을 보내지 않았습니다");
        rig.AdvanceSeconds(10);
        var failed = AskHealth(rig, "failedCountHour");
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        StopFully(rig);
        // Then
        Assert.False(Directory.Exists(LdapFolder), "LDAP WAL 폴더가 생겼습니다");
        Assert.False(Directory.Exists(RpcFolder), "RPC WAL 폴더가 생겼습니다");
        Assert.Equal("0", failed);
    }

    // Scenario: PIPE-001/S-31 이전 실행이 남긴 WAL을 시작 직후 열고 시작은 기다리지 않는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-31")]
    public async Task PreviousWal_SlowSegmentRead_StartDoesNotWaitAndNewEventGoesFirst()
    {
        // Given
        WalSamples.WriteSegment(LdapFolder, 1, WalSamples.SegmentOf(1, WalSamples.Ldap("E1"), WalSamples.Ldap("E2"), WalSamples.Ldap("E3")));
        var transport = new FakeEventTransport();
        PortalRig? rig = null;
        using var created = rig = new PortalRig(new PortalRigOptions
        {
            Settings = QueueSettings(),
            Transport = transport,
            Mode = "Ldap",
            Customize = services => services.AddKeyedSingleton<IWalFolder>(
                EventOrigin.Ldap,
                (_, _) => new ScriptedWalFolder(new WalFolderFiles(LdapFolder, WalRig.Access), rig!.Clock) { OpenReadDelay = TimeSpan.FromMilliseconds(2000) }),
        });
        // When
        await rig.StartConnectedAsync().WaitAsync(TimeSpan.FromSeconds(20));
        var (run, stop) = RunConsumer(rig);
        PortalLossDriver.EnqueueLdap(rig, 1);
        // Then
        Assert.True(PortalRig.WaitUntil(() => transport.Received.Count == 1), "새 이벤트를 보내지 않았습니다");
        Assert.Equal(string.Empty, transport.Received[0].Source.Dn);
        Assert.DoesNotContain(rig.Log.Infos, line => line.StartsWith("이전 실행이 남긴 WAL", StringComparison.Ordinal));
        // 세그먼트 읽기의 2000ms 지연 타이머가 걸리기 전에 시계를 옮기면 그 시간이 지연에 들어가지 않으므로 타이머부터 기다린다.
        Assert.True(PortalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(2000))), "세그먼트 읽기 지연이 시작되지 않았습니다");
        rig.Advance(TimeSpan.FromMilliseconds(2000));
        Assert.True(PortalRig.WaitUntil(() => transport.Received.Count == 4), "이전 실행의 이벤트를 보내지 않았습니다");
        Assert.Contains("이전 실행이 남긴 WAL을 열었습니다: LDAP 못 보낸 이벤트 3개", rig.Log.Infos);
        Assert.Equal(["E1", "E2", "E3"], transport.Received.Skip(1).Select(item => item.Source.Dn));
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
    }

    // Scenario: PIPE-001/S-43 멈출 때 메모리 큐의 이벤트를 WAL로 옮기고 다시 시작하면 보낸다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-43")]
    public async Task StopWithQueuedEvents_SpillsToWalAndRestartSendsSameIds()
    {
        // Given
        string[] ids;
        IReadOnlyList<string> stopInfos;
        using (var before = new PortalRig(new PortalRigOptions { Settings = QueueSettings(), Mode = "Both" }))
        {
            await before.StartConnectedAsync();
            PortalLossDriver.EnqueueLdap(before, 2);
            PortalLossDriver.EnqueueRpc(before, 1);
            ids = [.. before.Get<EventMemoryQueue>().Snapshot().Select(item => item.MessageId)];
            // When
            StopFully(before);
            stopInfos = before.Log.Infos;
        }

        var transport = new FakeEventTransport();
        using var after = new PortalRig(new PortalRigOptions { Settings = QueueSettings(), Transport = transport, Mode = "Both" });
        await after.StartConnectedAsync();
        var (run, stop) = RunConsumer(after);
        // Then
        Assert.Contains(Moved, stopInfos);
        Assert.True(PortalRig.WaitUntil(() => transport.Received.Count == 3), "다시 시작한 뒤 세 이벤트를 보내지 않았습니다");
        Assert.Equal(ids.Order(StringComparer.Ordinal), transport.Received.Select(item => item.MessageId).Order(StringComparer.Ordinal));
        Assert.All(ids, id => Assert.Equal(36, id.Length));
        after.AdvanceSeconds(2);
        Assert.Equal("0", AskHealth(after, "failedCountHour"));
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
    }

    // Scenario: PIPE-001/S-45 멈춤은 정해진 순서로 하고 WAL 옮기기와 스트림 닫기를 함께 한다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-45")]
    public async Task StopWithSilentStream_SpillRunsBesideStreamCloseAndPositionIsSavedLast()
    {
        // Given
        using var rig = new CollectorRig(new CollectorRigOptions
        {
            Settings = new Dictionary<string, string>(QueueSettings()) { ["LdapCollectorUrls:0"] = CollectorRig.A, ["RpcCollectorUrls:0"] = CollectorRig.A },
        });
        rig.Rig.Collectors.Plan = rig.Rig.Collectors.Plan with { Gate = new TaskCompletionSource().Task };
        await rig.Rig.StartConnectedAsync();
        Assert.True(rig.WaitForLdapTargets(CollectorRig.A), "LDAP 전송 대상이 정해지지 않았습니다");
        rig.EnqueueLdap(1);
        rig.StartConsumer();
        Assert.True(PortalRig.WaitUntil(() => rig.Links.Deliveries.Count == 1), "스트림이 열리지 않았습니다");
        rig.StopConsumer();
        rig.Links.Node(CollectorRig.A).HangClose = true;
        rig.EnqueueLdap(3);
        var position = Path.Combine(LdapFolder, WalPositionFile.FileName);
        var connection = rig.Rig.Portal.Latest!;
        // When
        var stopping = rig.Rig.BeginStop();
        // Then
        for (var round = 0; round < 100 && !rig.Log.Infos.Contains(Moved); round++)
        {
            Assert.True(PortalRig.WaitUntil(() => rig.Log.Infos.Contains(Moved) || rig.Rig.Clock.ActiveTimerCount > 0));
            rig.Rig.Advance(TimeSpan.FromMilliseconds(20));
        }

        Assert.Contains(Moved, rig.Log.Infos);
        Assert.Contains(connection.Sent, text => PortalProbe.Type(text) == "heartbeat" && PortalProbe.PayloadText(text, "status") == "off");
        Assert.Equal(3, WalSamples.Documents(LdapFolder).Count);
        Assert.False(stopping.IsCompleted, "스트림 닫기를 기다리지 않고 멈췄습니다");
        Assert.False(File.Exists(position), "스트림 닫기가 끝나기 전에 진행 위치를 저장했습니다");
        rig.Rig.Advance(TimeSpan.FromMilliseconds(5000));
        Assert.True(await Task.WhenAny(stopping, Task.Delay(TimeSpan.FromSeconds(10))) == stopping, "5000ms 뒤에도 멈추지 않았습니다");
        Assert.True(File.Exists(position), "멈춘 뒤 진행 위치 파일이 없습니다");
    }
}
