using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Startup;

/// <summary>
/// 안전 잠금 판단(BR-1, BR-2)의 계약: <c>new StartGate().Decide(new StartInputs(bool IsService, ProtectionMode Mode, string AccountName))</c>가
/// <c>StartDecision</c>(<c>bool ShouldStart</c>, <c>string? InfoLog</c>, <c>string? StatusReason</c>)을 돌려준다.
/// </summary>
public sealed class StartGateTests
{
    private const string ServiceMissing = "서비스로 실행되지 않아 LDAP 보호를 시작하지 않습니다";

    // Scenario: LDAP-002/S-01 서비스 모드와 보호 모드와 계정이 모두 맞을 때만 시작한다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-01")]
    [InlineData(true, ProtectionMode.Both, "SYSTEM", true, null)]
    [InlineData(true, ProtectionMode.Ldap, "SYSTEM", true, null)]
    [InlineData(false, ProtectionMode.Both, "SYSTEM", false, ServiceMissing)]
    [InlineData(true, ProtectionMode.Rpc, "SYSTEM", false, "보호 모드가 Rpc여서 LDAP 보호를 시작하지 않습니다")]
    [InlineData(true, ProtectionMode.Both, "NETWORK SERVICE", false, "SYSTEM 계정이 아니어서 LDAP 보호를 시작하지 않습니다 (계정 NETWORK SERVICE)")]
    [InlineData(false, ProtectionMode.Rpc, "NETWORK SERVICE", false, ServiceMissing)]
    public void Decide_ByServiceModeAndModeAndAccount_StartsOnlyWhenAllTrue(
        bool isService, ProtectionMode mode, string account, bool expectedStart, string? expectedLog)
    {
        var decision = new StartGate().Decide(new StartInputs(isService, mode, account));

        Assert.Equal(expectedStart, decision.ShouldStart);
        Assert.Equal(expectedLog, decision.InfoLog);
    }

    // Scenario: LDAP-002/S-01 서비스 모드와 보호 모드와 계정이 모두 맞을 때만 시작한다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-01")]
    [InlineData(true, ProtectionMode.Both, "NETWORK SERVICE", "DLL not injected into LSASS: 실행 계정이 SYSTEM이 아닙니다")]
    [InlineData(true, ProtectionMode.Both, "SYSTEM", null)]
    [InlineData(false, ProtectionMode.Both, "NETWORK SERVICE", null)]
    [InlineData(true, ProtectionMode.Rpc, "NETWORK SERVICE", null)]
    public void Decide_OnlyAccountMismatchRaisesStatusReason(bool isService, ProtectionMode mode, string account, string? expectedReason)
    {
        var decision = new StartGate().Decide(new StartInputs(isService, mode, account));

        Assert.Equal(expectedReason, decision.StatusReason);
    }
}
