using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Portal;

namespace Purplex.Agent.Integration.Tests.Portal;

/// <summary>실제 DPAPI로 만든 토큰 파일을 에이전트의 토큰 읽기가 푸는지 본다(PORTAL-001 BR-6, 4.5절). 설정 값 portal.dpapi가 true일 때만 돈다.</summary>
public sealed class PortalTokenDpapiIntegrationTests
{
    private const string AgentEntropy = "Purplex.Agent.PortalToken.v1";

    private static string WriteProtected(TempFolder folder, string token, string entropy)
    {
        var bytes = DpapiTestNative.ProtectForMachine(PortalIntegrationSupport.Utf8(token), PortalIntegrationSupport.Utf8(entropy));
        var path = folder.PathOf(".portal-token");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    // Scenario: PORTAL-001/S-12 컴퓨터 범위 DPAPI와 정해진 엔트로피로 만든 파일을 풀 수 있다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-12")]
    public void Read_FileProtectedWithAgentEntropy_ReturnsToken()
    {
        PortalIntegrationSupport.RequireDpapi();
        using var folder = new TempFolder();
        var path = WriteProtected(folder, "tok-it-0001", AgentEntropy);

        var read = new DpapiPortalTokenFile(path).Read();

        Assert.Equal(PortalTokenFileState.Decrypted, read.State);
        Assert.Equal("tok-it-0001", PortalTokenParser.Parse(read.Text!)?.Reveal());
    }

    // Scenario: PORTAL-001/S-13 다른 엔트로피로 만든 파일은 복호화 실패와 오류 코드가 된다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-13")]
    public void Read_FileProtectedWithOtherEntropy_ReturnsDecryptFailureWithCode()
    {
        PortalIntegrationSupport.RequireDpapi();
        using var folder = new TempFolder();
        var path = WriteProtected(folder, "tok-it-0002", "other");

        var read = new DpapiPortalTokenFile(path).Read();

        Assert.Equal(PortalTokenFileState.DecryptFailed, read.State);
        Assert.NotEqual(0u, read.ErrorCode);
        Assert.DoesNotContain("tok-it-0002", read.ToString(), StringComparison.Ordinal);
    }
}
