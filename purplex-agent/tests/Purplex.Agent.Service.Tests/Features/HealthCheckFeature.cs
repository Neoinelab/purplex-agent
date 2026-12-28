using System.Net;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 에이전트는 정해진 주기마다 스스로 상태를 점검해 상태 파일에 쓰고, 포털과 같은 사유를 보인다(HEALTH-001 BR-5~BR-7, BR-27, BR-31, BR-49).
/// 대체: 포털(MemoryPortal), 445 연결, 지표 HTTP 수신, 프로세스 목록, 시계. 상태 파일은 임시 ProgramData의 실제 파일이다.
/// </summary>
public sealed class HealthCheckFeature
{
    private const string PortalReason = "Collector disconnected: WebSocket";

    // Scenario: HEALTH-001/S-07 판정은 시작 직후 한 번, 그 뒤 30초마다 한다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-07")]
    public async Task Start_InjectionStuck_JudgesAtStartAndEveryThirtySeconds()
    {
        // Given
        using var rig = new HealthRig();
        rig.Host.Offsets.Block = new ManualResetEventSlim(false);
        // When
        var stamps = await WhenStartedAndAdvanced(rig, 2);
        // Then
        Assert.Equal(["2026-12-01T08:00:00Z", "2026-12-01T08:00:30Z", "2026-12-01T08:01:00Z"], stamps);
        Assert.Equal(0, rig.Host.Order.CountOf("주입 시도"));
    }

    // Scenario: HEALTH-001/S-23 판정이 켠 사유가 다음 포털 heartbeat에 보인다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-23")]
    public async Task LdapBufferFull_NextHeartbeatCarriesQueueFullReasonInTenFields()
    {
        // Given
        using var rig = new HealthRig(new HealthRigOptions
        {
            Mode = "Ldap",
            Settings = new Dictionary<string, string> { ["PipeEventBufferCapacity"] = "2", ["HeartbeatIntervalSec"] = "45" },
        });
        await rig.Portal.StartConnectedAsync();
        Assert.True(rig.WaitForTimestamp("2026-12-01T08:00:00Z"), "시작 직후 판정이 없습니다");
        // 가짜 LDAP DLL은 보고를 보내지 않으므로, 시계를 30초 넘게 옮겨도 protection_added 대기 사유가 켜지지 않게 시작 보고를 미리 넣는다.
        rig.Portal.Get<IProtectionEventSink>().OnProtectionAdded();
        GivenLdapBufferFull(rig);
        // When
        var heartbeat = WhenHeartbeatAfter(rig, 45);
        // Then
        var payload = PortalProbe.Payload(heartbeat);
        Assert.Equal(("fail", "Queue full 상태로 데이터 전송 불가"), (payload.GetProperty("status").GetString(), payload.GetProperty("message").GetString()));
        Assert.Equal(
            ["status", "startedAt", "message", "eventsSecond", "eventsMinute", "eventsHour", "acceptedPerDay", "failedCountHour", "pendingQueueCount", "logLevel"],
            payload.EnumerateObject().Select(property => property.Name));
    }

    // Scenario: HEALTH-001/S-33 사유가 바뀌지 않은 순간에는 포털 heartbeat와 상태 파일의 상태·메시지가 같다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-33")]
    public async Task UnchangedReasons_HeartbeatAndStatusFileSayTheSame()
    {
        // Given
        using var rig = new HealthRig(new HealthRigOptions { Mode = "Ldap" });
        await rig.Portal.StartConnectedAsync();
        Assert.True(rig.WaitForTimestamp("2026-12-01T08:00:00Z"), "시작 직후 판정이 없습니다");
        var reasons = rig.Portal.Get<StatusReasons>();
        reasons.Set(StatusReasonSlot.PortalConnection, PortalReason);
        reasons.Set(StatusReasonSlot.RpcNotInjected, "RPC protection not injected: spoolsv.exe(2048)");
        // When
        var heartbeat = WhenHeartbeatAfter(rig, 30);
        // Then
        Assert.True(rig.WaitForTimestamp("2026-12-01T08:00:30Z"), "30초 판정이 없습니다");
        var payload = PortalProbe.Payload(heartbeat);
        var expected = PortalReason + "; RPC protection not injected: spoolsv.exe(2048)";
        Assert.Equal(("fail", expected), (payload.GetProperty("status").GetString(), payload.GetProperty("message").GetString()));
        Assert.Equal(("fail", expected), (rig.ReadText("status"), rig.ReadText("message")));
    }

    // Scenario: HEALTH-001/S-37 서비스가 멈추면 마지막으로 off를 쓴다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-37")]
    public async Task Stop_WritesOffWithCurrentReasonsAndJudgesNoMore()
    {
        // Given
        using var rig = new HealthRig(new HealthRigOptions { Mode = "Ldap" });
        await rig.Portal.StartConnectedAsync();
        Assert.True(rig.WaitForTimestamp("2026-12-01T08:00:00Z"), "시작 직후 판정이 없습니다");
        rig.Portal.Get<StatusReasons>().Set(StatusReasonSlot.PortalConnection, PortalReason);
        // When
        rig.Host.StopAndMeasure();
        // Then
        var stopped = File.ReadAllBytes(rig.StatusFilePath);
        Assert.Equal(("off", "graceful shutdown"), (rig.ReadText("status"), rig.ReadText("message")));
        Assert.Equal([PortalReason], rig.ReadStatus()!.Value.GetProperty("reasons").EnumerateArray().Select(item => item.GetString()));
        rig.Host.Clock.Advance(TimeSpan.FromSeconds(90));
        Thread.Sleep(200);
        Assert.Equal(stopped, File.ReadAllBytes(rig.StatusFilePath));
    }

    // Scenario: HEALTH-001/S-54 지표 주소를 열지 못해도 서비스와 판정은 계속된다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-54")]
    public async Task MetricsOpenFails_WarnsOnceAndKeepsJudging()
    {
        // Given
        using var rig = new HealthRig(new HealthRigOptions { Mode = "Ldap", Settings = new Dictionary<string, string> { ["MetricsPort"] = "9101" } });
        rig.Host.MetricsListener.Failure = new HttpListenerException(183, "이미 사용 중 흉내");
        // When
        var stamps = await WhenStartedAndAdvanced(rig, 1);
        // Then
        Assert.Equal(["2026-12-01T08:00:00Z", "2026-12-01T08:00:30Z"], stamps);
        Assert.Equal(1, rig.Portal.Log.CountOf("WRN", "지표 HTTP 주소를 열지 못했습니다: http://localhost:9101/metrics (HttpListenerException)"));
        Assert.Empty(rig.Portal.Reasons);
        Assert.Equal("running", rig.ReadText("status"));
    }

    // 시작하고 30초씩 옮기며 판정마다 상태 파일의 timestamp를 모은다.
    private static async Task<List<string?>> WhenStartedAndAdvanced(HealthRig rig, int periods)
    {
        await rig.StartAsync();
        // 가짜 LDAP DLL은 보고를 보내지 않으므로, 시계를 30초 넘게 옮겨도 protection_added 대기 사유가 켜지지 않게 시작 보고를 미리 넣는다.
        rig.Portal.Get<IProtectionEventSink>().OnProtectionAdded();
        var stamps = new List<string?>();
        for (var period = 0; period <= periods; period++)
        {
            var expected = HealthSamples.StartedAt.AddSeconds(30 * period).ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
            if (period > 0)
            {
                rig.AdvanceSeconds(30);
            }

            rig.WaitForTimestamp(expected);
            stamps.Add(rig.ReadText("timestamp"));
        }

        return stamps;
    }

    // 판정 뒤에 LDAP 수신 버퍼를 넘치게 해서 가득 참 표시가 켜지게 한다(LDAP-001 BR-80).
    private static void GivenLdapBufferFull(HealthRig rig)
    {
        var buffer = rig.Portal.Get<ReceiveBuffer>();
        for (var index = 0; index < 3; index++)
        {
            buffer.TryAdd(LdapEvents.Search(id: index));
        }
    }

    private static string WhenHeartbeatAfter(HealthRig rig, int seconds)
    {
        rig.AdvanceSeconds(seconds);
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Portal.Latest!.Sent.Any(text => PortalProbe.Type(text) == "heartbeat")), "heartbeat가 나가지 않았습니다");
        return rig.Portal.Portal.Latest!.Sent.Last(text => PortalProbe.Type(text) == "heartbeat");
    }
}
