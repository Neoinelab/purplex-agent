namespace Purplex.Agent.Core.Portal;

/// <summary>포털 주소 계산(BR-12). 설정 검증이 http·https 절대 주소임을 이미 보장한다.</summary>
public static class PortalAddress
{
    private const string Https = "https://";
    private const string Http = "http://";

    public static string WebSocketUrl(string portalUrl, string path)
    {
        ArgumentNullException.ThrowIfNull(portalUrl);
        ArgumentNullException.ThrowIfNull(path);
        var joined = portalUrl.TrimEnd('/') + path;
        if (joined.StartsWith(Https, StringComparison.OrdinalIgnoreCase))
        {
            return "wss://" + joined[Https.Length..];
        }

        return joined.StartsWith(Http, StringComparison.OrdinalIgnoreCase) ? "ws://" + joined[Http.Length..] : joined;
    }

    /// <summary>주소 방식이 정하는 실제 암호화 여부. PortalTls와 어긋나면 이 값을 따른다.</summary>
    public static bool UsesTls(string portalUrl)
    {
        ArgumentNullException.ThrowIfNull(portalUrl);
        return portalUrl.StartsWith(Https, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>인증서 이름 비교와 로컬 IP 조회에 쓰는 호스트 이름.</summary>
    public static string Host(string url)
    {
        ArgumentNullException.ThrowIfNull(url);
        return new Uri(url, UriKind.Absolute).Host;
    }
}
