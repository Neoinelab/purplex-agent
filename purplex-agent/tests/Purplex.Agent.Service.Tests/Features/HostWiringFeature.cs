using Purplex.Agent.Core.Applying;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Support;
using Serilog;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 서비스 모드일 때만 실제 구성 요소를 조립한다(LDAP-002 BR-71).
/// 계약: <see cref="ExecutionEnvironment"/>에 <c>bool IsService</c>와 <c>string AccountName</c>이 있고,
/// <c>AgentHostFactory.Build</c>는 안전 잠금이 시작을 허락한 환경에서만 <c>LdapChannelWiring.AddLdapChannels</c>를 부른다.
/// 시험은 호스트를 만들기만 하고 시작하지 않으며, 등록 여부는 컨테이너에서 <see cref="ApplyTracker"/>를 찾을 수 있는지로 본다.
/// </summary>
public sealed class HostWiringFeature : IDisposable
{
    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    public void Dispose() => _harness.Dispose();

    // Scenario: LDAP-002/S-71 서비스 모드일 때만 실제 구성 요소를 조립한다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-71")]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void BuildHost_RegistersLdapChannelsOnlyInServiceMode(bool isService, bool wired)
    {
        _harness.IsService = isService;
        var environment = _harness.CreateEnvironment();
        var loaded = SettingsLoader.Load(environment, []);
        using var logger = new LoggerConfiguration().CreateLogger();

        using var host = new AgentHostFactory(environment, new HostStartSignal()).Build(loaded, logger);

        var registered = host.Services.GetService(typeof(ApplyTracker)) is not null;
        Assert.Equal(wired, registered);
        Assert.Equal(wired, host.Services.GetService(typeof(LdapProtectionHost)) is not null);
    }
}
