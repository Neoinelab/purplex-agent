using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Collector;
using Purplex.Agent.TestEnvironment;
using static Purplex.Agent.Integration.Tests.Collector.CollectorIntegrationSupport;

namespace Purplex.Agent.Integration.Tests.Collector;

/// <summary>실제 Collector가 새 서비스 이름으로 이벤트를 받고, 시험용 인증서로 mTLS 연결한다(COLL-001 BR-81).</summary>
public sealed class RealCollectorIntegrationTests
{
    private static async Task<SendResult> SendAsync(RealTransport real, NormalizedEvent item)
    {
        using var cancel = new CancellationTokenSource(Limit);
        return await real.Transport.SendAsync(item, cancel.Token);
    }

    /// <summary>https 주소면 TLS 값 셋을 모두 요구한다. http면 암호화 없이 보낸다.</summary>
    private static CollectorTransportSettings SettingsFor(string url) =>
        url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? Mutual(IntegrationValues.Require("collector.tlsCertPath"), IntegrationValues.Require("collector.tlsKeyPath"), IntegrationValues.Require("collector.tlsCaCertPath"))
            : Plain();

    // Scenario: COLL-001/S-67 실제 Collector가 새 서비스 이름으로 이벤트를 받는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-67")]
    public async Task Send_RealCollector_BothStreamsCloseWithOneAccepted()
    {
        var url = IntegrationValues.Require("collector.url");
        await using var real = new RealTransport(SettingsFor(url));
        real.Transport.UseTargets(CollectorChannel.Ldap, [url]);
        real.Transport.UseTargets(CollectorChannel.Rpc, [url]);

        var ldap = await SendAsync(real, CollectorSamples.Ldap("search-blocked"));
        var rpc = await SendAsync(real, CollectorSamples.Rpc("call-blocked-tcp"));
        await real.Transport.CloseAllAsync(CancellationToken.None);

        Assert.Equal((SendResultKind.Sent, SendResultKind.Sent), (ldap.Kind, rpc.Kind));
        Assert.Contains($"Collector 스트림을 닫았습니다: LDAP gRPC {url} (보냄 1, 받음 1, 실패 0)", real.Log.Infos);
        Assert.Contains($"Collector 스트림을 닫았습니다: RPC gRPC {url} (보냄 1, 받음 1, 실패 0)", real.Log.Infos);
    }

    // Scenario: COLL-001/S-68 실제 Collector와 시험용 인증서로 mTLS 연결한다
    [Fact]
    [Trait("Scenario", "COLL-001/S-68")]
    public async Task Send_RealCollectorWithTestCertificates_SendsAndRefusesWithoutCertificate()
    {
        var url = IntegrationValues.Require("collector.url");
        Assert.StartsWith("https://", url, StringComparison.OrdinalIgnoreCase);
        var settings = SettingsFor(url);
        await using var withCertificate = new RealTransport(settings);
        await using var withoutCertificate = new RealTransport(settings with { Tls = settings.Tls with { CertPath = string.Empty } });
        withCertificate.Transport.UseTargets(CollectorChannel.Ldap, [url]);
        withoutCertificate.Transport.UseTargets(CollectorChannel.Ldap, [url]);

        var sent = await SendAsync(withCertificate, CollectorSamples.Ldap("search-blocked"));
        var refused = await SendAsync(withoutCertificate, CollectorSamples.Ldap("add-allowed"));

        Assert.Equal(SendResultKind.Sent, sent.Kind);
        Assert.Equal(new SendResult(SendResultKind.Retryable, "mTLS 클라이언트 인증서가 설정되지 않았습니다 (GrpcTlsCertPath가 비어 있음)"), refused);
        Assert.Empty(withoutCertificate.Links.Addresses);
        Assert.DoesNotContain(withCertificate.Links.Addresses, address => address.StartsWith("http://", StringComparison.OrdinalIgnoreCase));
    }
}
