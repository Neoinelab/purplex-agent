using System.Text.Json;

namespace Purplex.Agent.Core.Portal.Collectors;

public sealed record CollectorListResult(bool Failed, string? FailureCause, IReadOnlyList<CollectorNode> Nodes, IReadOnlyList<PortalLogEntry> Logs);

/// <summary>Collector 목록 응답 본문을 읽어 실행 중인 노드만 남긴다(BR-47~BR-50).</summary>
public static class CollectorListReader
{
    public const int BodyLimit = 1048576;

    /// <summary>본문이 1,048,576바이트를 넘으면 실패한다. 어댑터는 상한+1바이트까지 읽어 넘긴다.</summary>
    public static CollectorListResult Read(byte[] body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.Length > BodyLimit)
        {
            return Fail("응답이 상한 1048576바이트를 넘음");
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Array ? Collect(document.RootElement) : Fail(NotArray);
        }
        catch (JsonException)
        {
            return Fail(NotArray);
        }
    }

    private static string NotArray => "응답이 JSON 배열이 아님";

    private static CollectorListResult Fail(string cause) => new(true, cause, [], []);

    private static CollectorListResult Collect(JsonElement array)
    {
        var scan = new CollectorNodeScan();
        var received = 0;
        foreach (var element in array.EnumerateArray())
        {
            received++;
            scan.Add(received, element);
        }

        return new CollectorListResult(false, null, scan.Nodes, scan.Finish(received));
    }
}
