using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Communication.Portal;

/// <summary>Collector REST 요청의 서버 인증서 검증 콜백. 판단은 Core <c>PortalCertificateJudge</c> 한 곳이다(PORTAL-003 BR-45). 주소가 http://이면 null이다.</summary>
public static class CollectorCertificateCallback
{
    public static RemoteCertificateValidationCallback? Create(CollectorListRequest request, X509Certificate2? privateCa)
    {
        ArgumentNullException.ThrowIfNull(request);
        return RestCertificate.Create(request.Url, request.InsecureSkipVerify, privateCa);
    }
}
