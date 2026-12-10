using System.Security.Cryptography.X509Certificates;
using Purplex.Agent.Communication.Collector;
using Purplex.Agent.Communication.Tests.Collector;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Collector;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.TestEnvironment;
using static Purplex.Agent.Integration.Tests.Collector.CollectorIntegrationSupport;

namespace Purplex.Agent.Integration.Tests.Collector;

/// <summary>실제 HTTP/2 연결로 루프백 모의 Collector에 이벤트가 도착한다(COLL-001 BR-80·BR-81).</summary>
public sealed class LoopbackCollectorIntegrationTests : IDisposable
{
    private static readonly string[] AfterXStopped = ["e6", "e7", "e8", "e9", "e10"];

    private readonly TempFolder _folder = new();

    private static NormalizedEvent Ldap(int number) =>
        CollectorSamples.Normalize(CollectorSamples.LdapEntry("search-blocked") with { NativeEventId = number });

    private static NormalizedEvent Numbered(int number) =>
        CollectorSamples.Normalize(CollectorSamples.LdapEntry("search-blocked") with { Dn = $"e{number}", NativeEventId = number });

    private static async Task<SendResult> SendAsync(RealTransport real, NormalizedEvent item)
    {
        using var cancel = new CancellationTokenSource(Limit);
        return await real.Transport.SendAsync(item, cancel.Token);
    }

    // Scenario: COLL-001/S-63 루프백 모의 Collector와 mTLS로 연결한다
    [Fact]
    [Trait("Scenario", "COLL-001/S-63")]
    public async Task Send_MutualTlsLoopback_ServerSeesClientCertificateAndOtherCaIsRejected()
    {
        RequireLoopback();
        var cert = IntegrationValues.Require("collector.tlsCertPath");
        var key = IntegrationValues.Require("collector.tlsKeyPath");
        Assert.True(File.Exists(IntegrationValues.Require("collector.tlsCaCertPath")), "collector.tlsCaCertPath 파일이 없습니다");
        using var loopbackCa = CreateCa("purplex-loopback-ca");
        using var otherCa = CreateCa("purplex-other-ca");
        var caPath = _folder.Write("loopback-ca.crt", loopbackCa.ExportCertificatePem());
        var trusted = new LoopbackCollectorRecord();
        var untrusted = new LoopbackCollectorRecord();
        await using var good = await LoopbackCollector.StartAsync(trusted, CreateLoopbackServer(loopbackCa));
        await using var bad = await LoopbackCollector.StartAsync(untrusted, CreateLoopbackServer(otherCa));
        await using var first = new RealTransport(Mutual(cert, key, caPath));
        await using var second = new RealTransport(Mutual(cert, key, caPath));
        first.Transport.UseTargets(CollectorChannel.Ldap, [good.Address]);
        second.Transport.UseTargets(CollectorChannel.Ldap, [bad.Address]);

        var accepted = await SendAsync(first, Ldap(1));
        var rejected = await SendAsync(second, Ldap(2));
        await first.Transport.CloseAllAsync(CancellationToken.None);

        Assert.Equal(SendResultKind.Sent, accepted.Kind);
        Assert.True(trusted.ClientCertificates >= 1, "서버가 클라이언트 인증서를 받지 못했습니다");
        Assert.Equal(1, trusted.LdapStreams.Sum(stream => stream.Count));
        Assert.Equal(SendResultKind.Retryable, rejected.Kind);
        Assert.Empty(untrusted.LdapStreams.SelectMany(stream => stream));
    }

    // Scenario: COLL-001/S-64 루프백 모의 Collector가 LDAP·RPC 이벤트를 정해진 필드로 받는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-64")]
    public async Task Send_PlainLoopback_ReceivesExampleFieldsInRotatedStreamsOverOneConnection()
    {
        RequireLoopback();
        var record = new LoopbackCollectorRecord();
        await using var collector = await LoopbackCollector.StartAsync(record);
        await using var real = new RealTransport(Plain(maxMessages: 2));
        real.Transport.UseTargets(CollectorChannel.Ldap, [collector.Address]);
        real.Transport.UseTargets(CollectorChannel.Rpc, [collector.Address]);

        var results = new List<SendResult>();
        foreach (var item in new[] { Ldap(1), Ldap(2), Ldap(3), CollectorSamples.Rpc("call-blocked-tcp") })
        {
            results.Add(await SendAsync(real, item));
        }

        await real.Transport.CloseAllAsync(CancellationToken.None);

        Assert.All(results, result => Assert.Equal(SendResultKind.Sent, result.Kind));
        Assert.True(SpinWait.SpinUntil(() => record.LdapStreams.Sum(stream => stream.Count) == 3, Limit));
        // 서버는 새 스트림 처리기가 시작한 순서로 스트림을 기록하므로 스트림 사이의 순서는 보지 않고, 어느 이벤트가 같은 스트림에 실렸는지를 본다.
        var names = real.SentLog.Records.Where(sent => sent.Channel == CollectorChannel.Ldap)
            .Select((sent, index) => (sent.MessageId, Name: $"e{index + 1}")).ToDictionary(pair => pair.MessageId, pair => pair.Name);
        var streams = record.LdapStreams.Select(stream => string.Join(",", stream.Select(message => names[message.MessageId]))).Order(StringComparer.Ordinal);
        Assert.Equal(["e1,e2", "e3"], streams);
        Assert.Equal([1], record.RpcStreams.Select(stream => stream.Count));
        Assert.Equal(1, record.Connections);
        foreach (var message in record.LdapStreams.SelectMany(stream => stream))
        {
            CollectorSamples.AssertMatches("ldap-search-blocked", number => WireText.Render(message, number));
        }

        CollectorSamples.AssertMatches("rpc-call-blocked-tcp", number => WireText.Render(record.RpcStreams[0][0], number));
    }

    // Scenario: COLL-001/S-65 루프백 모의 Collector 하나를 멈추면 다른 하나로 넘어간다
    [Fact]
    [Trait("Scenario", "COLL-001/S-65")]
    public async Task Send_OneLoopbackStops_FailsOverAndReasonTurnsOnWhenBothStop()
    {
        RequireLoopback();
        var xRecord = new LoopbackCollectorRecord();
        var yRecord = new LoopbackCollectorRecord();
        var x = await LoopbackCollector.StartAsync(xRecord);
        var y = await LoopbackCollector.StartAsync(yRecord);
        await using var real = new RealTransport(Plain());
        real.Transport.UseTargets(CollectorChannel.Ldap, [x.Address, y.Address]);
        var results = new List<SendResult>();

        for (var number = 1; number <= 10; number++)
        {
            if (number == 6)
            {
                await x.DisposeAsync();
            }

            results.Add(await SendAsync(real, Numbered(number)));
        }

        var yBefore = yRecord.LdapStreams.Sum(stream => stream.Count);
        await y.DisposeAsync();
        for (var number = 11; number <= 13; number++)
        {
            await SendAsync(real, Numbered(number));
            await Task.Delay(TimeSpan.FromMilliseconds(4500));
        }

        Assert.All(results, result => Assert.Equal(SendResultKind.Sent, result.Kind));
        Assert.Equal(10, xRecord.LdapStreams.Sum(stream => stream.Count) + yBefore);
        var atY = yRecord.LdapStreams.SelectMany(stream => stream).Select(message => message.Dn).ToList();
        Assert.All(AfterXStopped, dn => Assert.Contains(dn, atY));
        Assert.StartsWith(
            "Collector disconnected after 3 consecutive attempts: LDAP gRPC - ",
            real.Reasons.Get(StatusReasonSlot.LdapCollector) ?? string.Empty,
            StringComparison.Ordinal);
    }

    // Scenario: COLL-001/S-66 루프백 모의 Collector에게 목록을 묻는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-66")]
    public async Task Refresh_PortalFails_AsksLoopbackCollectorForMembers()
    {
        RequireLoopback();
        var yRecord = new LoopbackCollectorRecord();
        await using var y = await LoopbackCollector.StartAsync(yRecord);
        var xRecord = new LoopbackCollectorRecord { Members = [("m1", "127.0.0.1", y.Port)] };
        await using var x = await LoopbackCollector.StartAsync(xRecord);
        var found = new FoundCollectors();
        var discovery = new CollectorDiscovery(
            new CollectorDiscoverySources(new FakePortalCollectorSource(), new GrpcCollectorMemberSource(new GrpcCollectorLinkFactory(), new CollectorCredentialFiles(new CollectorTlsSettings(), new Purplex.Agent.Core.Tests.Fakes.ListAgentLog()))),
            new CollectorDiscoveryOptions(new CollectorFallbacks([x.Address], []), Tls: false),
            new CollectorDiscoveryRuntime(found, TimeProvider.System, new Purplex.Agent.Core.Tests.Fakes.ListAgentLog()));

        using var cancel = new CancellationTokenSource(Limit);
        await discovery.RefreshAsync(cancel.Token);

        Assert.Equal(["/purplex.collector.v1.AgentClusterService/GetClusterMembers"], xRecord.UnaryPaths);
        Assert.Equal([$"127.0.0.1:{y.Port}"], found.Nodes.Select(node => $"{node.Ip}:{node.GrpcPort}"));
    }

    public void Dispose() => _folder.Dispose();
}
