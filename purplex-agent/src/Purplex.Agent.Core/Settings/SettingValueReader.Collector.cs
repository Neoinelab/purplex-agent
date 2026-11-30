using System.Globalization;

namespace Purplex.Agent.Core.Settings;

/// <summary>Collector 키 검증(COLL-001 4.6절). 허용 문구는 스펙 표의 글자 그대로다.</summary>
internal sealed partial class SettingValueReader
{
    private const string FallbackUrlAllowed = "GrpcTls에 맞는 http:// 또는 https://로 시작하고 포트가 있으며 경로·쿼리·조각·사용자 정보가 없는 절대 URL";
    private const string OutputModeAllowed = "raw, enriched";

    /// <summary>부호를 허용하는 정수로, 상한 이하만 받는다. 0 이하가 "끔"이라는 뜻은 쓰는 쪽이 정한다.</summary>
    public int IntUpTo(string key, int fallback, int maximum)
    {
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        if (int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) && number <= maximum)
        {
            return number;
        }

        Reject(key, value, $"{maximum.ToString(CultureInfo.InvariantCulture)} 이하의 정수");
        return fallback;
    }

    /// <summary><see cref="IntInRange"/>와 같지만 허용 문구 끝에 "정수"를 붙인다(4.6절 표).</summary>
    public int WholeNumberInRange(string key, int fallback, IntRange range)
    {
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= range.Minimum && number <= range.Maximum)
        {
            return number;
        }

        Reject(key, value, $"{range.Minimum.ToString(CultureInfo.InvariantCulture)}~{range.Maximum.ToString(CultureInfo.InvariantCulture)} 정수");
        return fallback;
    }

    public CollectorOutputMode OutputMode(CollectorOutputMode fallback)
    {
        const string key = SettingKeys.GrpcOutputMode;
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        if (EnumText.TryParse<CollectorOutputMode>(value, out var parsed))
        {
            return parsed;
        }

        Reject(key, value, OutputModeAllowed);
        return fallback;
    }

    /// <summary>목록 키의 항목을 번호 순서로 읽는다. 항목마다 주소 형식을 보고, 틀린 항목은 "키:번호"로 알린다.</summary>
    public IReadOnlyList<string> FallbackUrls(string key, bool tls)
    {
        var items = new SortedDictionary<int, (string Name, string Value)>();
        foreach (var (name, value) in _values)
        {
            if (CollectorListItem.IndexOf(name, key) is { } index)
            {
                items[index] = (name[SettingKeys.Prefix.Length..], value);
            }
        }

        var accepted = new List<string>(items.Count);
        foreach (var (name, value) in items.Values)
        {
            if (CollectorFallbackUrl.IsValid(value, tls))
            {
                accepted.Add(value);
            }
            else
            {
                Reject(name, value, FallbackUrlAllowed);
            }
        }

        return accepted;
    }
}
