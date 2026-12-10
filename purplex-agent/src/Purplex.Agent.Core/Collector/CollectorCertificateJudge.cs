using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace Purplex.Agent.Core.Collector;

/// <summary>Collector가 내민 인증서, 함께 보낸 중간 인증서, Windows 기본 검증 결과.</summary>
public sealed record CollectorCertificateCheck(X509Certificate2 Server, IReadOnlyList<X509Certificate2> Intermediates, SslPolicyErrors DefaultErrors);

/// <summary>
/// Collector 인증서 검증(COLL-001 BR-60). CA를 지정하면 그 CA로 이어지는지만 본다. 이름과 Windows 신뢰 저장소는 보지 않는다.
/// 기존 Collector 인증서가 접속 IP 없이도 그대로 연결되게 하려는 것이다.
/// </summary>
public static class CollectorCertificateJudge
{
    public static bool Accepts(bool insecureSkipVerify, X509Certificate2? privateCa, CollectorCertificateCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);
        if (insecureSkipVerify)
        {
            return true;
        }

        if (privateCa is null)
        {
            return check.DefaultErrors == SslPolicyErrors.None;
        }

        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(privateCa);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.ExtraStore.AddRange(check.Intermediates.ToArray());
        return chain.Build(check.Server);
    }
}
