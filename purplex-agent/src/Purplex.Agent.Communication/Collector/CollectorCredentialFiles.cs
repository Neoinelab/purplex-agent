using System.Security.Cryptography.X509Certificates;
using Purplex.Agent.Core.Collector;

namespace Purplex.Agent.Communication.Collector;

/// <summary>연결 만들기 요청을 준비했거나, 인증서 파일 문제로 연결을 시도하지 않을 원인(C1~C4)이다.</summary>
internal sealed record CollectorLinkPreparation(CollectorLinkRequest? Request, string? Failure);

/// <summary>
/// 새 연결마다 인증서·개인키·CA 파일을 읽는다(COLL-001 BR-59·BR-61). 고친 파일이 서비스를 다시 시작하지 않아도 다음 연결부터 쓰이게 하려는 것이다.
/// 읽지 못하면 연결을 시도하지 않는다. 암호화 없이 보내는 식으로 우회하지 않는다. 원인 글자에는 경로와 예외 형식만 넣는다(BR-62).
/// </summary>
internal static class CollectorCredentialFiles
{
    public static CollectorLinkPreparation Prepare(string address, CollectorTlsSettings tls)
    {
        if (!tls.Enabled)
        {
            return new CollectorLinkPreparation(new CollectorLinkRequest(address, null, new CollectorServerTrust(tls.InsecureSkipVerify, null)), null);
        }

        if (tls.CertPath.Length == 0)
        {
            return Failed(CollectorCause.CertificatePathMissing);
        }

        if (tls.KeyPath.Length == 0)
        {
            return Failed(CollectorCause.KeyPathMissing);
        }

        X509Certificate2 client;
        try
        {
            client = ReadClient(tls.CertPath, tls.KeyPath);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return Failed(CollectorCause.CertificateUnreadable(tls.CertPath, exception));
        }

        X509Certificate2? ca = null;
        try
        {
            ca = tls.CaCertPath.Length == 0 ? null : new X509Certificate2(File.ReadAllBytes(tls.CaCertPath));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            client.Dispose();
            return Failed(CollectorCause.CaUnreadable(tls.CaCertPath, exception));
        }

        return new CollectorLinkPreparation(new CollectorLinkRequest(address, client, new CollectorServerTrust(tls.InsecureSkipVerify, ca)), null);
    }

    private static CollectorLinkPreparation Failed(string cause) => new(null, cause);

    // PEM에서 읽은 키는 임시 키라 Windows TLS가 쓰지 못한다. PKCS#12로 한 번 옮겨 다시 읽는다.
    private static X509Certificate2 ReadClient(string certPath, string keyPath)
    {
        using var pem = X509Certificate2.CreateFromPemFile(certPath, keyPath);
        return new X509Certificate2(pem.Export(X509ContentType.Pkcs12));
    }
}
