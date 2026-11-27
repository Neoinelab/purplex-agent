using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace Purplex.Agent.Core.Portal;

public sealed record PortalCertificatePolicy(bool InsecureSkipVerify, X509Certificate2? PrivateCa);

/// <summary>Windows 기본 검증의 결과(<paramref name="DefaultErrors"/>)와 서버 인증서를 함께 넘긴다.</summary>
public sealed record PortalCertificateCheck(X509Certificate2 Server, string Host, SslPolicyErrors DefaultErrors);

/// <summary>포털 인증서 수락 판단(BR-13). 순수 계산이라 인증서 저장소나 네트워크를 쓰지 않는다.</summary>
public static class PortalCertificateJudge
{
    public static bool Accepts(PortalCertificatePolicy policy, PortalCertificateCheck check)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(check);
        if (policy.InsecureSkipVerify || check.DefaultErrors == SslPolicyErrors.None)
        {
            return true;
        }

        // 사설 CA를 믿는 것은 체인 오류 하나뿐이다. 이름 불일치가 섞이면 같은 CA의 다른 서버가 포털 행세를 할 수 있어 거부한다.
        var onlyChainErrors = check.DefaultErrors == SslPolicyErrors.RemoteCertificateChainErrors;
        return onlyChainErrors && policy.PrivateCa is not null && ChainsToPrivateCa(check.Server, policy.PrivateCa);
    }

    private static bool ChainsToPrivateCa(X509Certificate2 server, X509Certificate2 privateCa)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(privateCa);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        return chain.Build(server);
    }
}
