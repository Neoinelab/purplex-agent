using System.Security.Cryptography.X509Certificates;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Communication.Collector;

/// <summary>
/// 새 연결마다 인증서 파일을 읽는다(COLL-001 BR-59·BR-61). 읽지 못해도 연결은 한다.
/// 클라이언트 인증서가 없으면 인증서 없이, CA를 읽지 못하면 서버 검증 없이 연결하고 원인을 오류로 남긴다.
/// </summary>
public sealed class CollectorCredentialFiles
{
    private readonly CollectorTlsSettings _tls;
    private readonly IAgentLog _log;

    public CollectorCredentialFiles(CollectorTlsSettings tls, IAgentLog log)
    {
        _tls = tls;
        _log = log;
    }

    public CollectorLinkRequest Prepare(string address)
    {
        if (!_tls.Enabled)
        {
            return new CollectorLinkRequest(address, null, new CollectorServerTrust(_tls.InsecureSkipVerify, null));
        }

        var client = ReadClientOrNone();
        return new CollectorLinkRequest(address, client, ReadTrust());
    }

    private X509Certificate2? ReadClientOrNone()
    {
        if (_tls.CertPath.Length == 0)
        {
            return WithoutClient(CollectorCause.CertificatePathMissing);
        }

        if (_tls.KeyPath.Length == 0)
        {
            return WithoutClient(CollectorCause.KeyPathMissing);
        }

        try
        {
            using var pem = X509Certificate2.CreateFromPemFile(_tls.CertPath, _tls.KeyPath);
            return new X509Certificate2(pem.Export(X509ContentType.Pkcs12));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return WithoutClient(CollectorCause.CertificateUnreadable(_tls.CertPath, exception));
        }
    }

    private X509Certificate2? WithoutClient(string cause)
    {
        _log.Error(CollectorLogText.WithoutClientCertificate(cause));
        return null;
    }

    private CollectorServerTrust ReadTrust()
    {
        if (_tls.CaCertPath.Length == 0)
        {
            return new CollectorServerTrust(_tls.InsecureSkipVerify, null);
        }

        try
        {
            return new CollectorServerTrust(_tls.InsecureSkipVerify, new X509Certificate2(File.ReadAllBytes(_tls.CaCertPath)));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _log.Error(CollectorLogText.WithoutVerification(CollectorCause.CaUnreadable(_tls.CaCertPath, exception)));
            return new CollectorServerTrust(true, null);
        }
    }
}
