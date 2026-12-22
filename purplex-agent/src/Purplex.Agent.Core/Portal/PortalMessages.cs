using System.Text.Json;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Core.Portal;

/// <summary>에이전트가 포털로 보내는 메시지의 글자(BR-27~BR-29, BR-42~BR-49). 계약 예시 파일과 바이트까지 같아야 한다.</summary>
public static class PortalMessages
{
    public static string Register(PortalIdentity identity) =>
        Envelope(identity, "register", writer =>
        {
            writer.WriteString("status", "running");
            writer.WriteString("startedAt", identity.StartedAt);
        });

    public static string Unregister(PortalIdentity identity) => Envelope(identity, "unregister", _ => { });

    public static string Heartbeat(PortalIdentity identity, PortalReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var status = PortalStatus.From(report.Reasons);
        return HeartbeatText(identity, report, status);
    }

    /// <summary>상태 사유가 있어도 off와 graceful shutdown을 보낸다(BR-47).</summary>
    public static string ShutdownHeartbeat(PortalIdentity identity, PortalReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return HeartbeatText(identity, report, PortalStatus.Off);
    }

    public static string Health(PortalIdentity identity, PortalReport report, PortalUsage usage)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(usage);
        var status = PortalStatus.From(report.Reasons);
        return Envelope(identity, "health", writer =>
        {
            PortalJson.WriteHeader(writer, true, string.Empty);
            writer.WriteString("status", status.Status);
            writer.WriteString("message", status.Message);
            WriteCounts(writer, report);
            writer.WriteNumber("cpuUsage", PortalUsageMath.Round(usage.Cpu));
            writer.WriteNumber("diskUsage", PortalUsageMath.Round(usage.Disk));
            writer.WriteNumber("memoryUsage", PortalUsageMath.Round(usage.Memory));
            writer.WriteString("startedAt", identity.StartedAt);
            writer.WriteString("logLevel", PortalLogLevels.Text(report.LogLevel));
        });
    }

    private static string HeartbeatText(PortalIdentity identity, PortalReport report, PortalStatus status) =>
        Envelope(identity, "heartbeat", writer =>
        {
            writer.WriteString("status", status.Status);
            writer.WriteString("startedAt", identity.StartedAt);
            writer.WriteString("message", status.Message);
            WriteCounts(writer, report);
            writer.WriteString("logLevel", PortalLogLevels.Text(report.LogLevel));
        });

    private static void WriteCounts(Utf8JsonWriter writer, PortalReport report)
    {
        var counts = report.Counts;
        writer.WriteNumber("eventsSecond", counts.EventsPerSecond);
        writer.WriteNumber("eventsMinute", counts.EventsPerMinute);
        writer.WriteNumber("eventsHour", counts.EventsPerHour);
        writer.WriteNumber("acceptedPerDay", counts.AcceptedPerDay);
        writer.WriteNumber("failedCountHour", counts.FailedCountHour);
        writer.WriteNumber("pendingQueueCount", report.PendingQueueCount);
    }

    /// <summary>요청과 같은 messageType의 봉투(PORTAL-001 BR-28·BR-31). payload는 이미 JSON 객체 글자라서 그대로 끼워 넣는다.</summary>
    public static string Response(PortalIdentity identity, string messageType, string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return Wrap(identity, messageType, writer =>
        {
            writer.WritePropertyName("payload");
            writer.WriteRawValue(payload);
        });
    }

    private static string Envelope(PortalIdentity identity, string messageType, Action<Utf8JsonWriter> writePayload) =>
        Wrap(identity, messageType, writer =>
        {
            writer.WriteStartObject("payload");
            writePayload(writer);
            writer.WriteEndObject();
        });

    private static string Wrap(PortalIdentity identity, string messageType, Action<Utf8JsonWriter> writePayloadProperty)
    {
        ArgumentNullException.ThrowIfNull(identity);
        return PortalJson.Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("messageType", messageType);
            writer.WriteString("agentId", identity.AgentId);
            writer.WriteString("agentIp", identity.AgentIp);
            writePayloadProperty(writer);
            writer.WriteEndObject();
        });
    }
}
