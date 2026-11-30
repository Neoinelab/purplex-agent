using System.Globalization;

namespace Purplex.Agent.Core.Settings;

/// <summary>포털 키 검증(PORTAL-001 BR-1). 허용 문구는 스펙 표의 글자 그대로다.</summary>
internal sealed partial class SettingValueReader
{
    private const string UrlAllowed = "http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL";
    private const string PathAllowed = "/로 시작하고 ?와 #이 없는 경로";

    public string PortalUrl(string fallback)
    {
        if (!TryGet(SettingKeys.ServerPortalUrl, out var value))
        {
            return fallback;
        }

        if (IsPlainHttpUrl(value))
        {
            return value;
        }

        Reject(SettingKeys.ServerPortalUrl, value, UrlAllowed);
        return fallback;
    }

    public string PortalPath(string fallback)
    {
        if (!TryGet(SettingKeys.WebSocketPath, out var value))
        {
            return fallback;
        }

        if (value.StartsWith('/') && value.AsSpan().IndexOfAny('?', '#') < 0)
        {
            return value;
        }

        Reject(SettingKeys.WebSocketPath, value, PathAllowed);
        return fallback;
    }

    /// <summary>대소문자를 가리지 않는 true·false.</summary>
    public bool Boolean(string key, bool fallback)
    {
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        if (bool.TryParse(value, out var parsed))
        {
            return parsed;
        }

        Reject(key, value, "true, false");
        return fallback;
    }

    public string OptionalFullPath(string key, string fallback)
    {
        if (!TryGet(key, out var value) || value.Length == 0)
        {
            return fallback;
        }

        if (Path.IsPathFullyQualified(value))
        {
            return value;
        }

        Reject(key, value, "빈 값 또는 절대 경로");
        return fallback;
    }

    /// <summary>시작값보다 작으면 허용 자리에 지금 시작값을 보인다. 정수가 아니거나 상한을 넘으면 표의 글자 그대로다.</summary>
    public int ReconnectMax(int fallback, int initial)
    {
        const string key = SettingKeys.ReconnectMaxDelaySec;
        if (!TryGet(key, out var value))
        {
            return fallback;
        }

        var isNumber = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number);
        if (isNumber && number >= initial && number <= PortalSettingRanges.MaxSeconds)
        {
            return number;
        }

        var belowInitial = isNumber && number <= PortalSettingRanges.MaxSeconds;
        var lower = belowInitial ? $"{SettingKeys.ReconnectInitialDelaySec}({initial.ToString(CultureInfo.InvariantCulture)})" : SettingKeys.ReconnectInitialDelaySec;
        Reject(key, value, $"{lower} 이상 3600 이하의 정수");
        return fallback;
    }

    private static bool IsPlainHttpUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var isHttp = uri.Scheme is "http" or "https";
        return isHttp && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0;
    }
}
