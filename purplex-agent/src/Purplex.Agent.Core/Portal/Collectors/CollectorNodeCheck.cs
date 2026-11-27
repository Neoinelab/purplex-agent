using System.Text.Json;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Portal.Collectors;

/// <summary>건너뛰는 이유. MissingStatus이면 L316, 아니면 L317이고 Cause가 원인이다.</summary>
internal sealed record CollectorNodeProblem(bool MissingStatus, string Cause)
{
    public string Text(int position, string id)
    {
        var where = $"{position}번째 노드 (id {RpcInputText.Tidy(id)})";
        return MissingStatus
            ? $"상태 값이 없는 Collector 노드를 건너뜁니다: {where}"
            : $"형식이 잘못된 Collector 노드를 건너뜁니다: {where}: {Cause}";
    }
}

/// <summary>노드 하나의 판정. Node도 Problem도 없으면 실행 중이 아니라서 조용히 건너뛴 것이다.</summary>
internal sealed record CollectorNodeVerdict(string Id, CollectorNode? Node, CollectorNodeProblem? Problem);

/// <summary>BR-48의 순서대로 노드 하나를 본다. 필드 이름은 대소문자까지 그대로 비교한다.</summary>
internal static class CollectorNodeCheck
{
    public static CollectorNodeVerdict Judge(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return Skip(string.Empty, new CollectorNodeProblem(false, "객체가 아님"));
        }

        var id = Text(element, "id") ?? string.Empty;
        if (Text(element, "status") is not { } status)
        {
            return Skip(id, new CollectorNodeProblem(true, string.Empty));
        }

        if (!string.Equals(status, "RUNNING", StringComparison.OrdinalIgnoreCase))
        {
            return Skip(id, null);
        }

        var ip = Text(element, "ip")?.Trim();
        if (string.IsNullOrEmpty(ip))
        {
            return Skip(id, new CollectorNodeProblem(false, "ip 없음"));
        }

        return element.TryGetProperty("grpcPort", out var port) && port.ValueKind == JsonValueKind.Number && port.TryGetInt32(out var number) && number is >= 1 and <= 65535
            ? new CollectorNodeVerdict(id, new CollectorNode(id, ip, number), null)
            : Skip(id, new CollectorNodeProblem(false, "grpcPort가 1~65535 정수가 아님"));
    }

    private static CollectorNodeVerdict Skip(string id, CollectorNodeProblem? problem) => new(id, null, problem);

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
