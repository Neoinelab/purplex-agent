using System.Text;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Tests.Contracts;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// HEALTH-001 4.2절 예의 상태 정보와 예시 파일. 키 목록은 제품 코드가 아니라 스펙 표에서 옮겨 적었다.
/// Service.Tests와 Integration.Tests도 링크해서 쓴다.
/// </summary>
public static class HealthSamples
{
    public static DateTimeOffset StartedAt { get; } = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    public static DateTimeOffset ExampleTimestamp { get; } = new(2026, 12, 1, 9, 0, 30, TimeSpan.Zero);

    /// <summary>상태 파일의 키 35개(4.2절 순서).</summary>
    public static IReadOnlyList<string> Keys { get; } =
    [
        "formatVersion", "agentId", "timestamp", "intervalSec", "status", "message", "reasons", "startedAt", "uptimeSec",
        "pendingQueueCount", "queueSizeMb", "eventsPerSecond", "eventsPerMinute", "eventsPerHour", "acceptedPerDay", "failedCount",
        "totalProcessed", "allowedCount", "blockedCount", "lastEventAt", "ldapRuleCount", "ldapRuleVersion", "rpcRuleCount",
        "rpcRuleVersion", "lastRuleDeployedAt", "cpuUsage", "memoryUsage", "diskUsage", "debugMode", "dllInjected",
        "grpcConnected", "portalConnected", "rpcInjectedCount", "rpcMissingCount", "logLevel",
    ];

    /// <summary>4.2절 예: 포털 연결 사유와 LDAP 버퍼 가득 참 사유가 켜진 판정.</summary>
    public static AgentHealth Example { get; } = new()
    {
        FormatVersion = 1,
        AgentId = "DC01",
        Timestamp = ExampleTimestamp,
        IntervalSec = 30,
        Status = "fail",
        Message = "Collector disconnected: WebSocket; Queue full 상태로 데이터 전송 불가",
        Reasons = ["Collector disconnected: WebSocket", "Queue full 상태로 데이터 전송 불가"],
        StartedAt = StartedAt,
        UptimeSec = 3630,
        PendingQueueCount = 12,
        QueueSizeMb = 0,
        EventsPerSecond = 3,
        EventsPerMinute = 120,
        EventsPerHour = 5400,
        AcceptedPerDay = 5400,
        FailedCount = 7,
        TotalProcessed = 5400,
        AllowedCount = 5390,
        BlockedCount = 10,
        LastEventAt = new DateTimeOffset(2026, 12, 1, 9, 0, 29, TimeSpan.Zero),
        LdapRuleCount = 4,
        LdapRuleVersion = "2026.11.02-1",
        RpcRuleCount = 2,
        RpcRuleVersion = string.Empty,
        LastRuleDeployedAt = new DateTimeOffset(2026, 12, 1, 8, 0, 5, TimeSpan.Zero),
        CpuUsage = 0.42,
        MemoryUsage = 1.25,
        DiskUsage = 61.3,
        DebugMode = false,
        DllInjected = true,
        GrpcConnected = true,
        PortalConnected = false,
        RpcInjectedCount = 18,
        RpcMissingCount = 0,
    };

    /// <summary>agent-status-running.json과 같은 값: 사유가 없고 포털이 연결된 판정.</summary>
    public static AgentHealth Running { get; } = Example with
    {
        Status = "running",
        Message = string.Empty,
        Reasons = [],
        PortalConnected = true,
    };

    /// <summary>예시 파일 하나를 UTF-8 바이트로 읽는다. 끝의 줄바꿈은 지운다(ContractSamples 규칙).</summary>
    public static byte[] FileBytes(string fileName) => Utf8(ContractSamples.ReadText("agent-health/" + fileName));

    public static string FileText(string fileName) => ContractSamples.ReadText("agent-health/" + fileName);

    public static string[] FileLines(string fileName) => FileText(fileName).Split('\n');

    public static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);
}
