using System.Text.Json;

namespace Purplex.Agent.Core.Events;

/// <summary>JSON 객체에서 이벤트 값을 엄격히 꺼낸다. 형식이 틀리면 JsonException을 던져 읽는 쪽이 줄을 버리게 한다.</summary>
internal readonly struct EntryFields
{
    private readonly JsonElement _root;

    public EntryFields(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("이벤트 줄이 JSON 객체가 아닙니다");
        }

        _root = root;
    }

    public bool Has(string name) => _root.TryGetProperty(name, out _);

    public string Text(string name)
    {
        if (!_root.TryGetProperty(name, out var value))
        {
            return string.Empty;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : throw Wrong(name);
    }

    public string RequiredText(string name) => Has(name) ? Text(name) : throw Missing(name);

    public long Number(string name) => _root.TryGetProperty(name, out var value) ? ReadNumber(name, value) : 0;

    /// <summary>필수이며 0 이상인 정수. 음수나 정수가 아닌 값은 줄을 버리게 던진다.</summary>
    public long RequiredCount(string name)
    {
        var number = RequiredNumber(name);
        return number >= 0 ? number : throw Wrong(name);
    }

    public long RequiredNumber(string name) =>
        _root.TryGetProperty(name, out var value) ? ReadNumber(name, value) : throw Missing(name);

    public bool Flag(string name)
    {
        if (!_root.TryGetProperty(name, out var value))
        {
            return false;
        }

        return value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : throw Wrong(name);
    }

    public IReadOnlyList<string> List(string name)
    {
        if (!_root.TryGetProperty(name, out var value))
        {
            return [];
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            throw Wrong(name);
        }

        return [.. value.EnumerateArray().Select(item => item.ValueKind == JsonValueKind.String ? item.GetString()! : throw Wrong(name))];
    }

    private static long ReadNumber(string name, JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : throw Wrong(name);

    private static JsonException Wrong(string name) => new($"이벤트 줄의 {name} 형식이 맞지 않습니다");

    private static JsonException Missing(string name) => new($"이벤트 줄에 {name}이 없습니다");
}
