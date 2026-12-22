using System.Text.Encodings.Web;
using System.Text.Json;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Core.Health;

/// <summary>상태 파일의 바이트를 만든다(4.2절). BOM·줄바꿈·공백이 없는 한 줄이고, 한글은 이스케이프하지 않는다.</summary>
public static class AgentHealthDocument
{
    private static readonly JsonWriterOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static byte[] Write(AgentHealth health)
    {
        ArgumentNullException.ThrowIfNull(health);
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, Options))
        {
            WriteObject(json, health);
        }

        return stream.ToArray();
    }

    private static void WriteObject(Utf8JsonWriter json, AgentHealth health)
    {
        json.WriteStartObject();
        json.WriteNumber("formatVersion", health.FormatVersion);
        json.WriteString("agentId", health.AgentId);
        json.WriteString("timestamp", Stamp(health.Timestamp));
        json.WriteNumber("intervalSec", health.IntervalSec);
        json.WriteString("status", health.Status);
        json.WriteString("message", health.Message);
        json.WriteStartArray("reasons");
        foreach (var reason in health.Reasons)
        {
            json.WriteStringValue(reason);
        }

        json.WriteEndArray();
        json.WriteString("startedAt", Stamp(health.StartedAt));
        WriteCounts(json, health);
        WriteRules(json, health);
        WriteUsage(json, health);
        WriteLinks(json, health);
        json.WriteEndObject();
    }

    private static void WriteCounts(Utf8JsonWriter json, AgentHealth health)
    {
        json.WriteNumber("uptimeSec", health.UptimeSec);
        json.WriteNumber("pendingQueueCount", health.PendingQueueCount);
        json.WriteNumber("queueSizeMb", Rounded(health.QueueSizeMb));
        json.WriteNumber("eventsPerSecond", health.EventsPerSecond);
        json.WriteNumber("eventsPerMinute", health.EventsPerMinute);
        json.WriteNumber("eventsPerHour", health.EventsPerHour);
        json.WriteNumber("acceptedPerDay", health.AcceptedPerDay);
        json.WriteNumber("failedCount", health.FailedCount);
        json.WriteNumber("totalProcessed", health.TotalProcessed);
        json.WriteNumber("allowedCount", health.AllowedCount);
        json.WriteNumber("blockedCount", health.BlockedCount);
        json.WriteString("lastEventAt", Stamp(health.LastEventAt));
    }

    private static void WriteRules(Utf8JsonWriter json, AgentHealth health)
    {
        json.WriteNumber("ldapRuleCount", health.LdapRuleCount);
        json.WriteString("ldapRuleVersion", health.LdapRuleVersion);
        json.WriteNumber("rpcRuleCount", health.RpcRuleCount);
        json.WriteString("rpcRuleVersion", health.RpcRuleVersion);
        json.WriteString("lastRuleDeployedAt", Stamp(health.LastRuleDeployedAt));
    }

    private static void WriteUsage(Utf8JsonWriter json, AgentHealth health)
    {
        json.WriteNumber("cpuUsage", Rounded(health.CpuUsage));
        json.WriteNumber("memoryUsage", Rounded(health.MemoryUsage));
        json.WriteNumber("diskUsage", Rounded(health.DiskUsage));
    }

    private static void WriteLinks(Utf8JsonWriter json, AgentHealth health)
    {
        json.WriteBoolean("debugMode", health.DebugMode);
        json.WriteBoolean("dllInjected", health.DllInjected);
        json.WriteBoolean("grpcConnected", health.GrpcConnected);
        json.WriteBoolean("portalConnected", health.PortalConnected);
        json.WriteNumber("rpcInjectedCount", health.RpcInjectedCount);
        json.WriteNumber("rpcMissingCount", health.RpcMissingCount);
        json.WriteString("logLevel", PortalLogLevels.Text(health.LogLevel));
    }

    // 시각은 UTC로 바꾸고 초 아래를 버리며(PORTAL-001 BR-43), 없으면 빈 글자다.
    private static string Stamp(DateTimeOffset? time) => time is { } value ? PortalTimestamp.StartedAt(value) : string.Empty;

    private static double Rounded(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
