using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Core.Tests.PortalLogs;

/// <summary>PORTAL-003 시험이 같이 쓰는 요청 만들기와 응답 읽기. Service.Tests도 링크해서 쓴다.</summary>
public static class LogSamples
{
    public static readonly string[] OrderedKeys = ["header", "chunkIndex", "totalChunks", "chunkData"];

    /// <summary>포털이 보낸 요청 글자를 에이전트가 읽은 그대로의 내용(data, 없으면 전체)으로 바꾼다.</summary>
    public static string Content(string requestJson) =>
        PortalReader.Read(new UTF8Encoding(false).GetBytes(requestJson), true).Message!.Content;

    public static string Request(string messageType, object? data = null) =>
        data is null
            ? JsonSerializer.Serialize(new { messageType })
            : JsonSerializer.Serialize(new { messageType, data });

    public static string LevelRequest(string level) => Request("log_level_change", new { level });

    public static string RuntimeRequest(int lines) => Request("log_runtime", new { lines });

    public static string DownloadRequest(string fileName) => Request("log_file_download", new { fileName });

    public static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    public static (bool Success, string Message) Header(string payload)
    {
        var header = Parse(payload).GetProperty("header");
        return (header.GetProperty("success").GetBoolean(), header.GetProperty("message").GetString()!);
    }

    public static string[] Keys(JsonElement element) => [.. element.EnumerateObject().Select(property => property.Name)];

    public static string[] Lines(string payload) =>
        [.. Parse(payload).GetProperty("lines").EnumerateArray().Select(line => line.GetString()!)];

    /// <summary>조각 응답들의 chunkData를 풀어 chunkIndex 순서대로 이은 바이트.</summary>
    public static byte[] Joined(IEnumerable<string> chunkPayloads)
    {
        var parts = chunkPayloads
            .Select(Parse)
            .OrderBy(payload => payload.GetProperty("chunkIndex").GetInt32())
            .Select(payload => Convert.FromBase64String(payload.GetProperty("chunkData").GetString()!));
        return [.. parts.SelectMany(part => part)];
    }

    /// <summary>0부터 <paramref name="modulo"/> 직전까지를 되풀이한 바이트. 조각 경계가 어긋나면 값이 달라지게 한다.</summary>
    public static byte[] Pattern(int length, int modulo = 251)
    {
        var bytes = new byte[length];
        for (var index = 0; index < length; index++)
        {
            bytes[index] = (byte)(index % modulo);
        }

        return bytes;
    }
}
