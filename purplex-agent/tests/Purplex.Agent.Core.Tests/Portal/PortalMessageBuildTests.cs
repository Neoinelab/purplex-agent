using System.Globalization;
using System.Text.Json;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>에이전트가 포털로 보내는 메시지의 글자. 계약 예시 파일과 바이트까지 같아야 한다(PORTAL-001 BR-27~BR-29, BR-42~BR-49, BR-69).</summary>
public sealed class PortalMessageBuildTests
{
    private const string Disconnected = "Collector disconnected: WebSocket";

    private static void AssertSameBytes(string fixtureName, string actual) =>
        Assert.Equal(PortalSamples.Utf8(PortalSamples.Fixture(fixtureName)), PortalSamples.Utf8(actual));

    private static string[] Keys(JsonElement element) => element.EnumerateObject().Select(property => property.Name).ToArray();

    // Scenario: PORTAL-001/S-31 register 봉투가 계약 예시와 바이트까지 같다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-31")]
    public void Register_ExampleValues_EqualsFixtureBytes()
    {
        var text = PortalMessages.Register(PortalSamples.Identity);

        AssertSameBytes("register.agent.json", text);
        using var document = JsonDocument.Parse(text);
        Assert.Equal(["messageType", "agentId", "agentIp", "payload"], Keys(document.RootElement));
        Assert.False(document.RootElement.GetProperty("payload").TryGetProperty("messageType", out _));
    }

    // Scenario: PORTAL-001/S-45 상태 사유가 없는 heartbeat가 계약 예시와 같고 droppedCount가 없다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-45")]
    [Trait("Scenario", "PORTAL-005/S-03")]
    public void Heartbeat_NoReasons_EqualsFixtureWithoutDroppedCount()
    {
        var text = PortalMessages.Heartbeat(PortalSamples.Identity, PortalSamples.Report(0));

        AssertSameBytes("heartbeat-running.agent.json", text);
        using var document = JsonDocument.Parse(text);
        string[] expected =
        [
            "status", "startedAt", "message", "eventsSecond", "eventsMinute", "eventsHour",
            "acceptedPerDay", "failedCountHour", "pendingQueueCount", "logLevel",
        ];
        Assert.Equal(expected, Keys(document.RootElement.GetProperty("payload")));
    }

    // Scenario: PORTAL-001/S-46 상태 사유가 있으면 fail과 이은 사유를 보내고 한글은 \u로 적는다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-46")]
    [InlineData("heartbeat-fail.agent.json", Disconnected, null)]
    [InlineData("heartbeat-fail-korean.agent.json", "LDAP rules file invalid: 빈 규칙으로 시작했습니다", Disconnected)]
    public void Heartbeat_WithReasons_SendsFailAndJoinedMessage(string fixtureName, string first, string? second)
    {
        string[] reasons = second is null ? [first] : [first, second];

        var text = PortalMessages.Heartbeat(PortalSamples.Identity, PortalSamples.Report(7, reasons));

        AssertSameBytes(fixtureName, text);
    }

    // Scenario: PORTAL-001/S-47 health 응답이 계약 예시와 같다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-47")]
    [Trait("Scenario", "PORTAL-005/S-03")]
    public void Health_ExampleValues_EqualsFixtureAndRoundsMemory()
    {
        var usage = new PortalUsage(1.25, 75, 3.125);

        var text = PortalMessages.Health(PortalSamples.Identity, PortalSamples.Report(0), usage);

        AssertSameBytes("health.agent.json", text);
        using var document = JsonDocument.Parse(text);
        string[] expected =
        [
            "header", "status", "message", "eventsSecond", "eventsMinute", "eventsHour", "acceptedPerDay",
            "failedCountHour", "pendingQueueCount", "cpuUsage", "diskUsage", "memoryUsage", "startedAt", "logLevel",
        ];
        Assert.Equal(expected, Keys(document.RootElement.GetProperty("payload")));
    }

    [Theory]
    [InlineData(AgentLogLevel.Debug, "DEBUG")]
    [InlineData(AgentLogLevel.Information, "INFO")]
    [InlineData(AgentLogLevel.Warning, "WARN")]
    [InlineData(AgentLogLevel.Error, "ERROR")]
    public void HeartbeatAndHealth_LogLevel_CarriesCurrentLevelText(AgentLogLevel level, string text)
    {
        var report = PortalSamples.Report(0) with { LogLevel = level };

        var heartbeat = PortalMessages.Heartbeat(PortalSamples.Identity, report);
        var health = PortalMessages.Health(PortalSamples.Identity, report, new PortalUsage(1, 2, 3));

        Assert.Contains($"\"logLevel\":\"{text}\"", heartbeat, StringComparison.Ordinal);
        Assert.Contains($"\"logLevel\":\"{text}\"", health, StringComparison.Ordinal);
    }

    // Scenario: PORTAL-001/S-48 종료 heartbeat는 상태 사유가 있어도 off와 graceful shutdown이다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-48")]
    public void ShutdownHeartbeat_WithReason_IsOffAndGracefulShutdown()
    {
        var text = PortalMessages.ShutdownHeartbeat(PortalSamples.Identity, PortalSamples.Report(0, Disconnected));

        AssertSameBytes("heartbeat-off.agent.json", text);
    }

    // Scenario: PORTAL-001/S-63 unregister 봉투가 계약 예시와 같다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-63")]
    public void Unregister_ExampleValues_EqualsFixtureWithEmptyPayload()
    {
        var text = PortalMessages.Unregister(PortalSamples.Identity);

        AssertSameBytes("unregister.agent.json", text);
        using var document = JsonDocument.Parse(text);
        Assert.Empty(Keys(document.RootElement.GetProperty("payload")));
    }

    // Scenario: PORTAL-001/S-50 startedAt은 서비스 시작 시각을 UTC 초까지 적는다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-50")]
    [InlineData("2026-11-19 10:02:03.987 +09:00", "2026-11-19T01:02:03Z")]
    [InlineData("2026-11-19 01:02:03.000 +00:00", "2026-11-19T01:02:03Z")]
    [InlineData("2026-12-31 23:59:59.999 -05:00", "2027-01-01T04:59:59Z")]
    public void StartedAt_StartTime_FormatsUtcSeconds(string start, string expected)
    {
        var time = DateTimeOffset.ParseExact(start, "yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture);

        var text = PortalTimestamp.StartedAt(time);

        Assert.Equal(expected, text);
    }
}
