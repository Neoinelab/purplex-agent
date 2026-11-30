namespace Purplex.Agent.Core.Settings;

/// <summary>
/// 비상 주소 형식(COLL-001 4.6절, Q19): GrpcTls에 맞는 방식, 포트가 있음, 경로(/ 하나는 허용)·쿼리·조각·사용자 정보 없음.
/// 방식이 어긋나면 평문 주소에 TLS를 기대하는 식의 설정 실수를 시작 전에 드러내려고 오류로 본다.
/// </summary>
internal static class CollectorFallbackUrl
{
    public static bool IsValid(string text, bool tls)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var scheme = tls ? Uri.UriSchemeHttps : Uri.UriSchemeHttp;
        var plain = uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0 && uri.AbsolutePath == "/";
        return uri.Scheme == scheme && plain && HasWrittenPort(text);
    }

    // Uri는 기본 포트(80, 443)를 글자로 적었는지 알려 주지 않으므로 글자에서 직접 본다.
    private static bool HasWrittenPort(string text)
    {
        var start = text.IndexOf("://", StringComparison.Ordinal) + 3;
        var length = text.AsSpan(start).IndexOfAny('/', '?', '#');
        var authority = length < 0 ? text[start..] : text.Substring(start, length);
        var colon = authority.LastIndexOf(':');
        return colon > authority.LastIndexOf(']') && colon < authority.Length - 1 && authority[(colon + 1)..].All(char.IsAsciiDigit);
    }
}
