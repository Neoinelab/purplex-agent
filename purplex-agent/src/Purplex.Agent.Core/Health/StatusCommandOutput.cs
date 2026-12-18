using System.Globalization;
using System.Text.Json;

namespace Purplex.Agent.Core.Health;

/// <summary>읽은 상태 파일의 경로와 바이트. 파일을 여는 일은 명령이 맡는다.</summary>
public sealed record StatusFileContent(string Path, byte[] Bytes);

/// <summary>status 명령의 표준 출력 줄, 표준 오류 줄, 종료 코드.</summary>
public sealed record StatusCommandResult(IReadOnlyList<string> OutputLines, IReadOnlyList<string> ErrorLines, int ExitCode);

/// <summary>상태 파일을 4.3절 글자로 바꾸고 종료 코드를 정한다(BR-33~BR-36). 파일 없음·읽지 못함은 명령이 먼저 처리한다.</summary>
public static class StatusCommandOutput
{
    private const int SupportedVersion = 1;
    private const int StaleFactor = 3;

    // 메시지는 reason 줄들과 같은 내용이라 나머지 필드 줄에 다시 쓰지 않는다.
    private static bool IsListed(string key) => key is not ("formatVersion" or "status" or "message" or "reasons");

    public static StatusCommandResult Render(StatusFileContent file, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(file);
        try
        {
            using var document = JsonDocument.Parse(file.Bytes);
            return RenderRoot(file.Path, document.RootElement, now);
        }
        catch (JsonException)
        {
            return Fail($"상태 파일 형식이 올바르지 않습니다: {file.Path} (JSON이 아닙니다)");
        }
    }

    private static StatusCommandResult RenderRoot(string path, JsonElement root, DateTimeOffset now)
    {
        if (root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("formatVersion", out var version)
            && version.ValueKind == JsonValueKind.Number
            && version.TryGetInt64(out var number)
            && number != SupportedVersion)
        {
            return Fail($"상태 파일 형식 버전 {number.ToString(CultureInfo.InvariantCulture)}은(는) 이 명령이 읽지 못합니다: {path}");
        }

        var problem = StatusFileSchema.FirstProblem(root);
        var stamp = default(DateTimeOffset);
        if (problem is null && !TryParseStamp(root.GetProperty("timestamp").GetString()!, out stamp))
        {
            problem = "timestamp 형이 다름";
        }

        if (problem is not null)
        {
            return Fail($"상태 파일 형식이 올바르지 않습니다: {path} ({problem})");
        }

        return Show(root, (now - stamp).TotalSeconds);
    }

    private static StatusCommandResult Show(JsonElement root, double elapsedSeconds)
    {
        var elapsed = Math.Max(0, (long)Math.Floor(elapsedSeconds));
        var status = root.GetProperty("status").GetString()!;
        var limit = root.GetProperty("intervalSec").GetInt64() * StaleFactor;
        var stale = status != "off" && elapsed > limit;

        var lines = new List<string> { "status: " + status };
        if (stale)
        {
            lines.Add($"warning: 상태 파일이 {Number(elapsed)}초 동안 갱신되지 않았습니다 (기준 {Number(limit)}초). 서비스가 멈췄거나 응답하지 않을 수 있습니다");
        }

        lines.AddRange(root.GetProperty("reasons").EnumerateArray().Select(reason => "reason: " + reason.GetString()));
        foreach (var (key, _) in StatusFileSchema.Fields.Where(field => IsListed(field.Key)))
        {
            var text = FieldText(root.GetProperty(key));
            lines.Add(key == "timestamp" ? $"{key}: {text} ({Number(elapsed)}초 전)" : $"{key}: {text}");
        }

        return new StatusCommandResult(lines, [], status == "running" && !stale ? 0 : 1);
    }

    // 빈 글자는 -, 숫자는 파일에 적힌 글자 그대로다.
    private static string FieldText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() is { Length: > 0 } text ? text : "-",
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => value.GetRawText(),
    };

    private static bool TryParseStamp(string text, out DateTimeOffset stamp) =>
        DateTimeOffset.TryParseExact(text, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out stamp);

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static StatusCommandResult Fail(string message) => new([], [message], 2);
}
