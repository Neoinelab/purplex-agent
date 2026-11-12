using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Startup;

/// <summary>
/// RPC 안전 잠금 판단(RPC-004 BR-6, BR-7)의 계약: <c>new RpcStartGate().Decide(new StartInputs(bool IsService, ProtectionMode Mode, string AccountName))</c>가
/// <c>StartDecision</c>(<c>bool ShouldStart</c>, <c>string? InfoLog</c>, <c>string? StatusReason</c>)을 돌려준다(Core.Startup, 순수 코드).
/// 입력 형식은 LDAP 안전 잠금(<c>StartGate</c>)과 같은 <c>StartInputs</c>를 쓰고, 보는 순서는 모드, 서비스 모드, 계정이다.
/// </summary>
public sealed class RpcStartGateTests
{
    private const string NotService = "서비스로 실행되지 않아 RPC 보호를 시작하지 않습니다";
    private const string AccountReason = "RPC rules not applied by hook: 실행 계정이 SYSTEM이 아닙니다";

    // Scenario: RPC-004/S-05 보호 모드와 서비스 모드와 계정이 모두 맞을 때만 RPC 보호를 시작한다
    [Theory]
    [Trait("Scenario", "RPC-004/S-05")]
    [InlineData(ProtectionMode.Ldap, true, "SYSTEM", false, null, null)]
    [InlineData(ProtectionMode.Ldap, false, "NETWORK SERVICE", false, null, null)]
    [InlineData(ProtectionMode.Rpc, true, "SYSTEM", true, null, null)]
    [InlineData(ProtectionMode.Both, true, "SYSTEM", true, null, null)]
    [InlineData(ProtectionMode.Both, true, "system", true, null, null)]
    [InlineData(ProtectionMode.Rpc, false, "SYSTEM", false, NotService, null)]
    [InlineData(ProtectionMode.Both, false, "NETWORK SERVICE", false, NotService, null)]
    [InlineData(ProtectionMode.Rpc, true, "NETWORK SERVICE", false, "SYSTEM 계정이 아니어서 RPC 보호를 시작하지 않습니다 (계정 NETWORK SERVICE)", AccountReason)]
    [InlineData(ProtectionMode.Both, true, "LOCAL SERVICE", false, "SYSTEM 계정이 아니어서 RPC 보호를 시작하지 않습니다 (계정 LOCAL SERVICE)", AccountReason)]
    public void Decide_ByModeAndServiceModeAndAccount_StartsOnlyWhenAllTrueWithTableTexts(
        ProtectionMode mode, bool isService, string account, bool expectedStart, string? expectedLog, string? expectedReason)
    {
        // Given
        var inputs = new StartInputs(isService, mode, account);
        // When
        var decision = new RpcStartGate().Decide(inputs);
        // Then
        Assert.Equal(expectedStart, decision.ShouldStart);
        Assert.Equal(expectedLog, decision.InfoLog);
        Assert.Equal(expectedReason, decision.StatusReason);
    }
}
