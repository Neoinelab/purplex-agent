using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Communication.Portal;

/// <summary>WebSocket 핸드셰이크의 서버 인증서 검증 콜백을 만든다. 수락 판단은 Core의 <see cref="PortalCertificateJudge"/> 한 곳이다(BR-13).</summary>
public static class PortalCertificateCallback
{
    /// <summary>주소가 ws://이면 검증 대상이 없으므로 null이다(BR-15).</summary>
    public static RemoteCertificateValidationCallback? Create(PortalConnectRequest request, X509Certificate2? privateCa)
    {
        var uri = new Uri(request.Url, UriKind.Absolute);
        if (!string.Equals(uri.Scheme, "wss", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var policy = new PortalCertificatePolicy(request.InsecureSkipVerify, privateCa);
        var host = uri.Host;
        return (_, certificate, _, errors) =>
        {
            if (certificate is null)
            {
                return false;
            }

            using var server = new X509Certificate2(certificate);
            return PortalCertificateJudge.Accepts(policy, new PortalCertificateCheck(server, host, errors));
        };
    }
}
