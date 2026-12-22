using Purplex.Agent.Core.Settings;
using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>새 사유도 포털 health의 status·message에 그대로 실리고 필드 구성은 바뀌지 않는다(HEALTH-001 BR-26, BR-27).</summary>
public sealed class PortalHealthReasonTests
{
    // Scenario: HEALTH-001/S-34 새 사유가 있어도 포털 health 응답은 13개 필드 그대로다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-34")]
    public void Health_Port445ReasonOn_KeepsFourteenFieldsAndCarriesReason()
    {
        var reasons = new StatusReasons(new ListAgentLog());
        reasons.Set(StatusReasonSlot.Port445, "AD server down: port 445 unreachable");
        var report = new PortalReport(reasons.Current, PortalSamples.Counts(), 2, AgentLogLevel.Information);

        var text = PortalMessages.Health(PortalSamples.Identity, report, new PortalUsage(1, 2, 3));

        using var document = JsonDocument.Parse(text);
        var payload = document.RootElement.GetProperty("payload");
        Assert.Equal(
            ["header", "status", "message", "eventsSecond", "eventsMinute", "eventsHour", "acceptedPerDay", "failedCountHour",
                "pendingQueueCount", "cpuUsage", "diskUsage", "memoryUsage", "startedAt", "logLevel"],
            payload.EnumerateObject().Select(property => property.Name));
        Assert.Equal(("fail", "AD server down: port 445 unreachable"), (payload.GetProperty("status").GetString(), payload.GetProperty("message").GetString()));
    }
}
