using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Purplex.Agent.Core.Collector;

namespace Purplex.Agent.Communication.Collector;

/// <summary>Collector 서버 인증서 검증 콜백. 수락 판단은 포털과 같은 Core <see cref="PortalCertificateJudge"/> 한 곳이다(COLL-001 BR-60).</summary>
public static class CollectorTrustCallback
{
    public static RemoteCertificateValidationCallback Create(CollectorServerTrust trust)
    {
        ArgumentNullException.ThrowIfNull(trust);
        return (_, certificate, chain, errors) =>
        {
            if (certificate is null)
            {
                return false;
            }

            using var server = new X509Certificate2(certificate);
            X509Certificate2[] intermediates = chain is null ? [] : [.. chain.ChainElements.Select(element => element.Certificate)];
            return CollectorCertificateJudge.Accepts(trust.InsecureSkipVerify, trust.PrivateCa, new CollectorCertificateCheck(server, intermediates, errors));
        };
    }
}
