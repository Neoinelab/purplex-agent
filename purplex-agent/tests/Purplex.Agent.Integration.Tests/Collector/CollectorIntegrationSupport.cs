using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Purplex.Agent.Communication.Collector;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Tests.Collector;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Integration.Tests.Collector;

/// <summary>연결 만들기 요청을 기록하고 실제 어댑터에 넘긴다(암호화 없는 연결 시도가 없었는지 본다).</summary>
internal sealed class RecordingLinkFactory : ICollectorLinkFactory
{
    private readonly GrpcCollectorLinkFactory _inner = new();
    private readonly List<string> _addresses = [];

    public IReadOnlyList<string> Addresses
    {
        get { lock (_addresses) { return [.. _addresses]; } }
    }

    public ICollectorLink Create(CollectorLinkRequest request)
    {
        lock (_addresses)
        {
            _addresses.Add(request.Address);
        }

        return _inner.Create(request);
    }
}

/// <summary>보낸 이벤트 기록 대역. "보냄"이 된 순서대로 기록을 모은다.</summary>
internal sealed class SentMessageIds : ISentEventLog
{
    private readonly List<SentEventRecord> _records = [];

    public IReadOnlyList<SentEventRecord> Records
    {
        get { lock (_records) { return [.. _records]; } }
    }

    public void Add(SentEventRecord record)
    {
        lock (_records)
        {
            _records.Add(record);
        }
    }
}

/// <summary>실제 Collector 전송 창구(실제 gRPC 어댑터, 실제 시계)와 그 로그·상태 사유.</summary>
internal sealed class RealTransport : IAsyncDisposable
{
    public RealTransport(CollectorTransportSettings settings)
    {
        Reasons = new StatusReasons(Log);
        Transport = new CollectorEventTransport(settings, new CollectorTransportPorts(Links, TimeProvider.System, Log) { Reasons = Reasons, SentLog = SentLog });
    }

    public ListAgentLog Log { get; } = new();

    /// <summary>"보냄"마다 남은 기록. 서버가 받은 메시지를 message_id로 보낸 이벤트와 잇는 데 쓴다.</summary>
    public SentMessageIds SentLog { get; } = new();

    public RecordingLinkFactory Links { get; } = new();

    public StatusReasons Reasons { get; }

    public CollectorEventTransport Transport { get; }

    public async ValueTask DisposeAsync() => await Transport.DisposeAsync();
}

/// <summary>Collector 연동 시험의 설정 값과 시험용 인증서.</summary>
internal static class CollectorIntegrationSupport
{
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    /// <summary>collector.mockLoopback이 true일 때만 돈다(BR-80).</summary>
    public static void RequireLoopback() =>
        Assert.Equal("true", IntegrationValues.Require("collector.mockLoopback"), ignoreCase: true);

    public static CollectorTransportSettings Plain(int maxMessages = 10000) => new()
    {
        AgentIp = CollectorSamples.AgentIp,
        StreamMaxMessages = maxMessages,
    };

    public static CollectorTransportSettings Mutual(string cert, string key, string ca) => new()
    {
        AgentIp = CollectorSamples.AgentIp,
        Tls = new CollectorTlsSettings { Enabled = true, CertPath = cert, KeyPath = key, CaCertPath = ca },
    };

    /// <summary>시험용 CA(개인 키 포함).</summary>
    public static X509Certificate2 CreateCa(string name)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={name}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        using var created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        return Reload(created);
    }

    /// <summary>CA가 서명하고 이름에 IP 127.0.0.1이 든 서버 인증서(개인 키 포함). Windows TLS가 쓸 수 있게 PFX로 다시 읽는다.</summary>
    public static X509Certificate2 CreateLoopbackServer(X509Certificate2 ca)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=127.0.0.1", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        using var signed = request.Create(ca, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(29), RandomNumberGenerator.GetBytes(8));
        using var withKey = signed.CopyWithPrivateKey(key);
        return Reload(withKey);
    }

    private static X509Certificate2 Reload(X509Certificate2 certificate)
    {
        return new X509Certificate2(certificate.Export(X509ContentType.Pfx), (string?)null, X509KeyStorageFlags.Exportable);
    }
}
