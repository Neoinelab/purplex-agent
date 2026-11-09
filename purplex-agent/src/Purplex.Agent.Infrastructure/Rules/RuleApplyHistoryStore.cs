using System.Globalization;
using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>
/// 적용 이력 파일(rule-apply-history.json, 4.6절). 새 항목이 맨 앞이고 100개까지 둔다.
/// 파일이 깨졌거나 쓰지 못해도 예외를 올리지 않고 경고만 남겨 규칙 적용 흐름을 막지 않는다(BR-77).
/// </summary>
public sealed class RuleApplyHistoryStore
{
    private const int SchemaVersion = 1;
    private const int MaxEntries = 100;

    private readonly object _gate = new();
    private readonly string _path;
    private readonly IAgentLog _log;

    public RuleApplyHistoryStore(string path, IAgentLog log)
    {
        _path = path;
        _log = log;
    }

    public void Record(AppliedRecord record)
    {
        lock (_gate)
        {
            var entries = LoadEntries();
            entries.Insert(0, ToElement(record));
            if (entries.Count > MaxEntries)
            {
                entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);
            }

            try
            {
                Save(entries);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _log.Warning($"적용 이력 파일을 쓰지 못했습니다: {exception.Message}");
            }
        }
    }

    /// <summary>현재 규칙 묶음 해시가 이력 맨 앞 항목과 같은가(BR-78).</summary>
    public bool IsAppliedByDll(string currentRulesetHash)
    {
        lock (_gate)
        {
            var newest = LoadEntries().FirstOrDefault();
            return newest.ValueKind == JsonValueKind.Object
                && newest.TryGetProperty("rulesetHash", out var hash)
                && hash.ValueEquals(currentRulesetHash);
        }
    }

    private static JsonElement ToElement(AppliedRecord record)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("sequence", record.Sequence);
            writer.WriteString("documentHash", record.DocumentHash);
            writer.WriteString("rulesetHash", record.RulesetHash);
            writer.WriteNumber("ruleCount", record.RuleCount);
            writer.WriteString("version", record.Version);
            if (record.UpdatedAt is { } updated)
            {
                writer.WriteString("updatedAt", updated.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
            }
            else
            {
                writer.WriteNull("updatedAt");
            }

            writer.WriteString("appliedAt", record.AppliedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
            writer.WriteEndObject();
        }

        using var parsed = JsonDocument.Parse(stream.ToArray());
        return parsed.RootElement.Clone();
    }

    private List<JsonElement> LoadEntries()
    {
        if (!File.Exists(_path))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(_path));
            var root = document.RootElement;
            if (root.GetProperty("schemaVersion").GetInt32() != SchemaVersion)
            {
                throw new JsonException("schemaVersion이 다릅니다");
            }

            return root.GetProperty("history").EnumerateArray().Select(entry => entry.Clone()).ToList();
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            _log.Warning($"적용 이력 파일을 읽지 못해 빈 이력으로 시작합니다: {exception.Message}");
            return [];
        }
    }

    private void Save(List<JsonElement> entries)
    {
        var temp = string.Create(CultureInfo.InvariantCulture, $"{_path}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = File.Create(temp))
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartObject();
                writer.WriteNumber("schemaVersion", SchemaVersion);
                writer.WriteStartArray("history");
                foreach (var entry in entries)
                {
                    entry.WriteTo(writer);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            File.Move(temp, _path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }
}
