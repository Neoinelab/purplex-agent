using System.Text.Json;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.InstallSetup;

/// <summary>
/// 설정 덮어쓰기 파일 내용과 빈 규칙 문서(INS-002 BR-18·BR-31·BR-33·BR-34). 기대하는 계약:
/// <c>SetupOverrideFile.Render(SetupOptions)</c>는 BOM 없는 UTF-8 바이트를, <c>EmptyRuleDocuments.For(파일 이름)</c>는 빈 문서 바이트를 돌려준다.
/// </summary>
public sealed class SetupContentTests
{
    private static readonly string CertDirectory = SetupSamples.DataPath("certs");

    private static (SetupPlan Plan, JsonElement Agent) PlanAndRender(IReadOnlyList<string> arguments)
    {
        var plan = SetupPlanner.Plan(arguments, SetupSamples.FakePaths, new Dictionary<string, string>());
        var bytes = SetupOverrideFile.Render(plan.Options!);
        Assert.NotEqual(0xEF, bytes[0]);
        var document = JsonDocument.Parse(bytes);
        Assert.Equal(["Agent"], document.RootElement.EnumerateObject().Select(property => property.Name));
        return (plan, document.RootElement.GetProperty("Agent").Clone());
    }

    private static IEnumerable<string> KeysOf(JsonElement agent) => agent.EnumerateObject().Select(property => property.Name);

    // Scenario: INS-002/S-07 모든 옵션을 주면 키 8개를 정해진 순서와 값으로 만든다
    [Fact]
    [Trait("Scenario", "INS-002/S-07")]
    public void Render_AllOptions_WritesEightKeysInOrderWithTypedValues()
    {
        // Given
        var arguments = SetupSamples.With(
            "SERVER_PORTAL_URL=https://portal.example:8443", "PROTECTION_MODE=ldap", "AGENT_ID=dc01", "USE_TLS=true", "GRPC_TLS=0");
        // When
        var (_, agent) = PlanAndRender(arguments);
        // Then
        Assert.Equal(
            ["ServerPortalUrl", "ProtectionMode", "AgentId", "PortalTls", "GrpcTls", "GrpcTlsCertPath", "GrpcTlsKeyPath", "GrpcTlsCaCertPath"],
            KeysOf(agent));
        Assert.Equal("https://portal.example:8443", agent.GetProperty("ServerPortalUrl").GetString());
        Assert.Equal("Ldap", agent.GetProperty("ProtectionMode").GetString());
        Assert.Equal("dc01", agent.GetProperty("AgentId").GetString());
        Assert.Equal(JsonValueKind.True, agent.GetProperty("PortalTls").ValueKind);
        Assert.Equal(JsonValueKind.False, agent.GetProperty("GrpcTls").ValueKind);
        Assert.Equal(Path.Combine(CertDirectory, "client.crt"), agent.GetProperty("GrpcTlsCertPath").GetString());
        Assert.Equal(Path.Combine(CertDirectory, "client.key"), agent.GetProperty("GrpcTlsKeyPath").GetString());
        Assert.Equal(Path.Combine(CertDirectory, "collector-ca.crt"), agent.GetProperty("GrpcTlsCaCertPath").GetString());
    }

    // Scenario: INS-002/S-08 옵션을 하나도 주지 않으면 인증서 경로 세 키만 쓰고 기본 인증서 폴더를 만든다
    [Fact]
    [Trait("Scenario", "INS-002/S-08")]
    public void Render_NoOptions_WritesOnlyCertificatePathsAndPlansDefaultCertificateFolder()
    {
        // Given
        var arguments = SetupSamples.Defaults();
        // When
        var (plan, agent) = PlanAndRender(arguments);
        // Then
        Assert.Equal(["GrpcTlsCertPath", "GrpcTlsKeyPath", "GrpcTlsCaCertPath"], KeysOf(agent));
        Assert.Equal(Path.Combine(CertDirectory, "client.crt"), agent.GetProperty("GrpcTlsCertPath").GetString());
        Assert.Equal(Path.Combine(CertDirectory, "client.key"), agent.GetProperty("GrpcTlsKeyPath").GetString());
        Assert.Equal(Path.Combine(CertDirectory, "collector-ca.crt"), agent.GetProperty("GrpcTlsCaCertPath").GetString());
        Assert.Equal(CertDirectory, plan.CertificateFolderToCreate);
    }

    // Scenario: INS-002/S-08 옵션을 하나도 주지 않으면 인증서 경로 세 키만 쓰고 기본 인증서 폴더를 만든다
    [Fact]
    [Trait("Scenario", "INS-002/S-08")]
    public async Task Run_NoOptions_WritesNoCertificateFiles()
    {
        // Given
        var files = new MemorySetupFiles();
        var runner = new SetupRunner(SetupSamples.FakePaths, SetupRigs.Ports(files), TimeProvider.System);
        // When
        await runner.RunAsync(SetupSamples.Defaults(), CancellationToken.None);
        // Then
        Assert.Contains(CertDirectory, files.Directories);
        Assert.DoesNotContain(files.Files.Keys, path => path.EndsWith(".crt", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".key", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".pem", StringComparison.OrdinalIgnoreCase));
    }

    // Scenario: INS-002/S-09 인증서 폴더를 주면 그 아래 경로를 쓰고 그 폴더는 건드리지 않는다
    [Fact]
    [Trait("Scenario", "INS-002/S-09")]
    public void Render_GivenCertificateFolder_UsesItsPathsAndPlansNoFolderChange()
    {
        // Given
        var arguments = SetupSamples.With(@"TLS_CERT_DIR=D:\pki\purplex");
        // When
        var (plan, agent) = PlanAndRender(arguments);
        // Then
        Assert.Equal(@"D:\pki\purplex\client.crt", agent.GetProperty("GrpcTlsCertPath").GetString());
        Assert.Equal(@"D:\pki\purplex\client.key", agent.GetProperty("GrpcTlsKeyPath").GetString());
        Assert.Equal(@"D:\pki\purplex\collector-ca.crt", agent.GetProperty("GrpcTlsCaCertPath").GetString());
        Assert.Null(plan.CertificateFolderToCreate);
    }

    // Scenario: INS-002/S-09 인증서 폴더를 주면 그 아래 경로를 쓰고 그 폴더는 건드리지 않는다
    [Fact]
    [Trait("Scenario", "INS-002/S-09")]
    public async Task Run_GivenCertificateFolder_NeverCreatesOrSecuresIt()
    {
        // Given
        var files = new MemorySetupFiles();
        var security = new FakeSetupSecurity();
        var runner = new SetupRunner(SetupSamples.FakePaths, SetupRigs.Ports(files, security), TimeProvider.System);
        // When
        await runner.RunAsync(SetupSamples.With(@"TLS_CERT_DIR=D:\pki\purplex"), CancellationToken.None);
        // Then
        Assert.DoesNotContain(files.Directories, path => path.StartsWith(@"D:\", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(security.Requests, request => request.Path.StartsWith(@"D:\", StringComparison.OrdinalIgnoreCase));
    }

    // Scenario: INS-002/S-10 설치 때 만드는 규칙 파일 내용은 contracts의 설치용 문서와 바이트가 같다
    // Scenario: LDAP-008/S-17 setup이 만드는 빈 규칙 파일의 바이트
    [Theory]
    [Trait("Scenario", "INS-002/S-10")]
    [Trait("Scenario", "LDAP-008/S-17")]
    [InlineData("ldap-rules.json", "ldap-install-default.json")]
    [InlineData("rpc-rules.json", "rpc-empty.json")]
    public void EmptyRuleDocuments_For_MatchesSampleFileBytes(string file, string fixture)
    {
        // Given
        var expected = File.ReadAllBytes(ContractSamples.PathOf("rules/" + fixture));
        // When
        var actual = EmptyRuleDocuments.For(file);
        // Then
        Assert.Equal(expected, actual);
    }
}
