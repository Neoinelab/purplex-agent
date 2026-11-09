using Purplex.Agent.Core.Applying;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Support;
using Serilog;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 안전 잠금이 거절하면 운영 호스트 조립은 어떤 통로 객체도 만들지 않고 BR-1 표의 로그(INF, 글자 그대로)만 남긴다(BR-71 해석).
/// 계정이 SYSTEM이 아닌 경우에만 상태 사유 <c>DLL not injected into LSASS: 실행 계정이 SYSTEM이 아닙니다</c>를 켠다.
/// 계약: <c>AgentHostFactory.Build</c>가 판단 결과를 넘겨받은 <c>Serilog.ILogger</c>에 INF로 남기고, 거절된 호스트의 컨테이너에서도
/// <c>StatusReasons</c>를 얻을 수 있어 <c>StatusReasonSlot.Injection</c> 자리를 읽을 수 있다. 통로 객체(<c>ApplyTracker</c>)는 등록되지 않는다.
/// </summary>
public sealed class HostSafetyGateFeature : IDisposable
{
    private const string AccountReason = "DLL not injected into LSASS: 실행 계정이 SYSTEM이 아닙니다";

    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();
    private readonly CollectedEvents _events = new();

    public void Dispose() => _harness.Dispose();

    // Scenario: LDAP-002/S-01 서비스 모드와 보호 모드와 계정이 모두 맞을 때만 시작한다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-01")]
    [InlineData(true, "Both", "NETWORK SERVICE", "SYSTEM 계정이 아니어서 LDAP 보호를 시작하지 않습니다 (계정 NETWORK SERVICE)", AccountReason)]
    [InlineData(false, "Both", "SYSTEM", "서비스로 실행되지 않아 LDAP 보호를 시작하지 않습니다", null)]
    [InlineData(false, "Rpc", "NETWORK SERVICE", "서비스로 실행되지 않아 LDAP 보호를 시작하지 않습니다", null)]
    [InlineData(true, "Rpc", "SYSTEM", "보호 모드가 Rpc여서 LDAP 보호를 시작하지 않습니다", null)]
    public void BuildHost_GateRejects_LogsTableMessageWithoutWiringAndReasonOnlyForAccount(
        bool isService, string mode, string account, string expectedLog, string? expectedReason)
    {
        // Given
        _harness.IsService = isService;
        _harness.AccountName = account;
        _harness.EnvironmentVariables["PURPLEX_Agent__ProtectionMode"] = mode;
        var environment = _harness.CreateEnvironment();
        var loaded = SettingsLoader.Load(environment, []);
        using var logger = new LoggerConfiguration().WriteTo.Sink(_events).CreateLogger();
        // When
        using var host = new AgentHostFactory(environment, new HostStartSignal()).Build(loaded, logger);
        // Then
        Assert.Contains(expectedLog, _events.Messages);
        Assert.Null(host.Services.GetService(typeof(ApplyTracker)));
        var reasons = (StatusReasons?)host.Services.GetService(typeof(StatusReasons));
        Assert.Equal(expectedReason, reasons?.Get(StatusReasonSlot.Injection));
        if (expectedReason is not null)
        {
            Assert.NotNull(reasons);
        }
    }

    // Scenario: LDAP-002/S-01 서비스 모드와 보호 모드와 계정이 모두 맞을 때만 시작한다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-01")]
    public void BuildHost_GateAllows_LogsNoRejectionMessage()
    {
        // Given
        _harness.IsService = true;
        _harness.AccountName = "SYSTEM";
        var environment = _harness.CreateEnvironment();
        var loaded = SettingsLoader.Load(environment, []);
        using var logger = new LoggerConfiguration().WriteTo.Sink(_events).CreateLogger();
        // When
        using var host = new AgentHostFactory(environment, new HostStartSignal()).Build(loaded, logger);
        // Then
        Assert.DoesNotContain(_events.Messages, line => line.Contains("LDAP 보호를 시작하지 않습니다", StringComparison.Ordinal));
        Assert.NotNull(host.Services.GetService(typeof(ApplyTracker)));
    }
}
