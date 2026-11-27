using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>시험용 사설 CA와 서버 인증서를 메모리에서 만든다(PORTAL-001 BR-68). 파일이나 인증서 저장소를 쓰지 않는다.</summary>
public static class PortalCertificates
{
    public static X509Certificate2 CreateCa(string name)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={name}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
    }

    /// <summary>주어진 CA가 서명한 서버 인증서. 이름(DNS)은 <paramref name="host"/>이다. 개인 키는 들어 있지 않다.</summary>
    public static X509Certificate2 CreateServer(X509Certificate2 ca, string host)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={host}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(host);
        request.CertificateExtensions.Add(names.Build());
        var serial = RandomNumberGenerator.GetBytes(8);
        serial[0] &= 0x7F;
        return request.Create(ca, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(29), serial);
    }

    /// <summary>파일에 쓸 수 있는 CA 인증서 바이트(공개 부분만).</summary>
    public static byte[] ExportPublic(X509Certificate2 certificate) => certificate.Export(X509ContentType.Cert);
}
