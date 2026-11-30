using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Communication.Portal;

/// <summary>REST 요청 두 가지(규칙 선적재, Collector 목록)가 WebSocket과 같은 인증서 검증 콜백을 쓰도록 주소와 설정만 받아 만든다.</summary>
internal static class RestCertificate
{
    private const string SchemeSeparator = "://";

    public static RemoteCertificateValidationCallback? Create(string url, bool insecureSkipVerify, X509Certificate2? privateCa) =>
        PortalCertificateCallback.Create(new PortalConnectRequest { Url = ToWebSocketScheme(url), InsecureSkipVerify = insecureSkipVerify }, privateCa);

    // 콜백을 만드는 쪽이 wss 주소만 검증하므로 https를 wss로, http를 ws로 바꿔 같은 판단을 쓴다.
    private static string ToWebSocketScheme(string url)
    {
        var rest = url[(url.IndexOf(SchemeSeparator, StringComparison.Ordinal) + SchemeSeparator.Length)..];
        return (url.StartsWith("https", StringComparison.OrdinalIgnoreCase) ? "wss" : "ws") + SchemeSeparator + rest;
    }
}
