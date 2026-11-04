using System.Globalization;

namespace Purplex.Agent.Core.Settings;

/// <summary>평탄화한 구성 값에서 Agent 키를 읽고 검증한다. 잘못된 값은 오류로 모으고 기본값을 돌려준다.</summary>
internal sealed class SettingValueReader
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _errors = [];

    public SettingValueReader(IReadOnlyDictionary<string, string?> values)
    {
        foreach (var (name, value) in values)
        {
            // 값이 null인 항목은 구역 노드이거나 비어 있는 설정이라 "키 없음"과 같게 본다.
            if (value is not null)
            {
                _values[name] = value;
            }
        }
    }

    public IReadOnlyList<string> Errors => _errors;

    public string AgentId(string fallback)
    {
        if (!TryGet(SettingKeys.AgentId, out var value))
        {
            return fallback;
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            Reject(SettingKeys.AgentId, value, "auto 또는 비어 있지 않은 이름");
            return fallback;
        }

        return string.Equals(value, "auto", StringComparison.OrdinalIgnoreCase) ? fallback : value;
    }

    public T Enumeration<T>(string key, T fallback)
        where T : struct, Enum
    {
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        if (EnumText.TryParse<T>(value, out var parsed))
        {
            return parsed;
        }

        Reject(key, value, EnumText.Allowed<T>());
        return fallback;
    }

    public string FullPath(string key, string fallback)
    {
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        if (Path.IsPathFullyQualified(value))
        {
            return value;
        }

        Reject(key, value, "절대 경로");
        return fallback;
    }

    public int Port(string key, int fallback)
    {
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        var isNumber = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var port);
        if (isNumber && port <= ushort.MaxValue)
        {
            return port;
        }

        Reject(key, value, "0~65535");
        return fallback;
    }

    private bool TryGet(string key, out string value)
    {
        var found = _values.TryGetValue(SettingKeys.Prefix + key, out var text);
        value = text ?? string.Empty;
        return found;
    }

    private void Reject(string key, string value, string allowed) =>
        _errors.Add(SettingsMessages.Invalid(SettingKeys.Prefix + key, value, allowed));
}
