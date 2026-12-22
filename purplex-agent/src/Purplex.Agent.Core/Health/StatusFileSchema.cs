using System.Text.Json;

namespace Purplex.Agent.Core.Health;

internal enum StatusFieldKind
{
    Text,
    Whole,
    Number,
    Flag,
    TextList,
}

/// <summary>상태 파일의 키 35개와 형(4.2절 순서). 읽는 쪽은 이 표로 형식 오류의 첫 원인을 찾는다(BR-36).</summary>
internal static class StatusFileSchema
{
    public static IReadOnlyList<(string Key, StatusFieldKind Kind)> Fields { get; } =
    [
        ("formatVersion", StatusFieldKind.Whole),
        ("agentId", StatusFieldKind.Text),
        ("timestamp", StatusFieldKind.Text),
        ("intervalSec", StatusFieldKind.Whole),
        ("status", StatusFieldKind.Text),
        ("message", StatusFieldKind.Text),
        ("reasons", StatusFieldKind.TextList),
        ("startedAt", StatusFieldKind.Text),
        ("uptimeSec", StatusFieldKind.Whole),
        ("pendingQueueCount", StatusFieldKind.Whole),
        ("queueSizeMb", StatusFieldKind.Number),
        ("eventsPerSecond", StatusFieldKind.Whole),
        ("eventsPerMinute", StatusFieldKind.Whole),
        ("eventsPerHour", StatusFieldKind.Whole),
        ("acceptedPerDay", StatusFieldKind.Whole),
        ("failedCount", StatusFieldKind.Whole),
        ("totalProcessed", StatusFieldKind.Whole),
        ("allowedCount", StatusFieldKind.Whole),
        ("blockedCount", StatusFieldKind.Whole),
        ("lastEventAt", StatusFieldKind.Text),
        ("ldapRuleCount", StatusFieldKind.Whole),
        ("ldapRuleVersion", StatusFieldKind.Text),
        ("rpcRuleCount", StatusFieldKind.Whole),
        ("rpcRuleVersion", StatusFieldKind.Text),
        ("lastRuleDeployedAt", StatusFieldKind.Text),
        ("cpuUsage", StatusFieldKind.Number),
        ("memoryUsage", StatusFieldKind.Number),
        ("diskUsage", StatusFieldKind.Number),
        ("debugMode", StatusFieldKind.Flag),
        ("dllInjected", StatusFieldKind.Flag),
        ("grpcConnected", StatusFieldKind.Flag),
        ("portalConnected", StatusFieldKind.Flag),
        ("rpcInjectedCount", StatusFieldKind.Whole),
        ("rpcMissingCount", StatusFieldKind.Whole),
        ("logLevel", StatusFieldKind.Text),
    ];

    /// <summary>키 순서대로 처음 만난 문제를 글자로 돌려준다. 문제가 없으면 null.</summary>
    public static string? FirstProblem(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return "JSON이 아닙니다";
        }

        foreach (var (key, kind) in Fields)
        {
            if (!root.TryGetProperty(key, out var value))
            {
                return key + " 없음";
            }

            if (!Matches(value, kind))
            {
                return key + " 형이 다름";
            }
        }

        return null;
    }

    private static bool Matches(JsonElement value, StatusFieldKind kind) => kind switch
    {
        StatusFieldKind.Text => value.ValueKind == JsonValueKind.String,
        StatusFieldKind.Whole => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
        StatusFieldKind.Number => value.ValueKind == JsonValueKind.Number,
        StatusFieldKind.Flag => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        _ => value.ValueKind == JsonValueKind.Array && value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String),
    };
}
