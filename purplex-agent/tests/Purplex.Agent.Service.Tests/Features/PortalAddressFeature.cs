using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 설정에서 연결 주소를 만들고 시작 때 경고하며 CA 파일을 시도마다 읽는다(PORTAL-001 BR-12~BR-16).</summary>
public sealed class PortalAddressFeature
{
    private const string Insecure = "포털 주소가 http://라서 토큰과 메시지가 암호화되지 않습니다";

    // Scenario: PORTAL-001/S-15 PortalTls와 주소 방식이 어긋나거나 http이면 시작 때 경고만 한다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-15")]
    [InlineData("http://10.0.0.9:18080", "true", "PortalTls(true)와 포털 주소의 방식(http)이 맞지 않아 주소의 방식을 따릅니다", true, "ws://10.0.0.9:18080/ws/agent")]
    [InlineData("https://mgmt-server:443", "false", "PortalTls(false)와 포털 주소의 방식(https)이 맞지 않아 주소의 방식을 따릅니다", false, "wss://mgmt-server:443/ws/agent")]
    [InlineData("http://10.0.0.9:18080", "false", null, true, "ws://10.0.0.9:18080/ws/agent")]
    public async Task Start_TlsMismatchOrHttp_WarnsOnceAndFollowsAddressScheme(string url, string tls, string? mismatch, bool insecure, string expectedUrl)
    {
        // Given
        var settings = new Dictionary<string, string> { ["ServerPortalUrl"] = url, ["PortalTls"] = tls };
        using var rig = new PortalRig(new PortalRigOptions { Settings = settings });
        // When
        await rig.StartAsync();
        rig.WaitForHandshakes(1);
        // Then
        var tlsWarnings = rig.Log.Warnings.Where(line => line.StartsWith("PortalTls(", StringComparison.Ordinal)).ToList();
        Assert.Equal(mismatch is null ? Array.Empty<string>() : [mismatch], tlsWarnings);
        Assert.Equal(insecure ? 1 : 0, rig.Log.CountOf("WRN", Insecure));
        Assert.Equal(expectedUrl, rig.Portal.Handshakes[0].Url);
        Assert.True(rig.WaitForConnection());
    }

    // Scenario: PORTAL-001/S-18 인증서 검증을 끄면 시작 때 경고를 한 번 남긴다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-18")]
    public async Task Start_InsecureSkipVerify_WarnsExactlyOnceAcrossRetries()
    {
        // Given
        var settings = new Dictionary<string, string> { ["PortalInsecureSkipVerify"] = "true" };
        using var rig = new PortalRig(new PortalRigOptions { Settings = settings });
        rig.Portal.Enqueue(2, PortalPlan.Reject(503));
        // When
        await rig.StartAsync();
        rig.WaitForHandshakes(1);
        rig.AdvanceSeconds(3);
        // Then
        Assert.True(rig.WaitForConnection());
        var expected = "포털 인증서 검증을 끕니다(PortalInsecureSkipVerify=true). 운영 환경에서는 쓰지 마세요";
        Assert.Equal(1, rig.Log.CountOf("WRN", expected));
        Assert.Equal(3, rig.Portal.Handshakes.Count);
    }

    // Scenario: PORTAL-001/S-19 CA 파일은 시도마다 읽고, 읽지 못하면 그 시도가 실패한다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-19")]
    public async Task Start_CaFileAppearsAfterFirstFailure_ReadsItAgainOnNextAttempt()
    {
        // Given
        using var folder = new TempFolder();
        var caPath = folder.PathOf("ca.cer");
        var settings = new Dictionary<string, string> { ["TlsCaCertPath"] = caPath };
        using var rig = new PortalRig(new PortalRigOptions { Settings = settings });
        // When
        await rig.StartAsync();
        var expected = $"포털에 연결하지 못했습니다: 포털 CA 인증서를 읽지 못했습니다: {caPath} (FileNotFoundException) (연속 실패 1번, 1.0초 뒤 다시 시도)";
        var failed = PortalRig.WaitUntil(() => rig.Log.CountOf("WRN", expected) == 1);
        var handshakesBefore = rig.Portal.Handshakes.Count;
        var bytes = PortalCertificates.ExportPublic(PortalCertificates.CreateCa("CA1"));
        File.WriteAllBytes(caPath, bytes);
        rig.AdvanceSeconds(1);
        // Then
        Assert.True(failed);
        Assert.Equal(0, handshakesBefore);
        Assert.True(rig.WaitForConnection());
        Assert.Equal(bytes, rig.Portal.Handshakes[0].CaCertificate);
    }
}
