using System.Globalization;

namespace Purplex.Agent.Core.Settings;

/// <summary>평탄화한 구성 값에서 Agent 키를 읽고 검증한다. 잘못된 값은 오류로 모으고 기본값을 돌려준다.</summary>
internal sealed partial class SettingValueReader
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

    public string NonBlank(string key, string fallback, string allowed)
    {
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        Reject(key, value, allowed);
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

    public int IntAtLeast(string key, int fallback, int minimum)
    {
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= minimum)
        {
            return number;
        }

        Reject(key, value, $"{minimum.ToString(CultureInfo.InvariantCulture)} 이상의 정수");
        return fallback;
    }

    /// <summary>부호를 허용하는 정수로, 상한 이하만 받는다. 0 이하를 어떻게 다룰지는 쓰는 쪽이 정한다.</summary>
    public int SignedIntAtMost(string key, int fallback, int maximum)
    {
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        if (int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) && number <= maximum)
        {
            return number;
        }

        Reject(key, value, $"{maximum.ToString(CultureInfo.InvariantCulture)} 이하의 정수, 0 이하면 끔");
        return fallback;
    }

    public int IntInRange(string key, int fallback, IntRange range)
    {
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= range.Minimum && number <= range.Maximum)
        {
            return number;
        }

        Reject(key, value, $"{range.Minimum.ToString(CultureInfo.InvariantCulture)}~{range.Maximum.ToString(CultureInfo.InvariantCulture)}");
        return fallback;
    }

    /// <summary>다른 키(기준)보다 커야 하는 정수. 값 하나가 아니라 두 키의 관계가 틀린 경우라 허용 문구에 기준 값을 보인다.</summary>
    public int IntGreaterThan(string key, int fallback, int baseline)
    {
        var present = TryGet(key, out var text);
        if (present && !int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
        {
            // 숫자가 아니면 관계가 아니라 값 자체가 틀렸으므로 기준 값을 보이지 않는다.
            Reject(key, text, $"{SettingKeys.RuleCheckIntervalSec}보다 큰 정수");
            return fallback;
        }

        var number = present ? int.Parse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) : fallback;
        if (number > baseline)
        {
            return number;
        }

        var shown = present ? text : number.ToString(CultureInfo.InvariantCulture);
        Reject(key, shown, $"{SettingKeys.RuleCheckIntervalSec}({baseline.ToString(CultureInfo.InvariantCulture)})보다 큰 정수");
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
