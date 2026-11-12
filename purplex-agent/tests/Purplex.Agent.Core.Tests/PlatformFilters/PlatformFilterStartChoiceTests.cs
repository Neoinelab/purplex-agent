using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.PlatformFilters;

/// <summary>
/// 내장 필터가 할 일을 두 안전 잠금 판정과 보호 모드로 한 곳에서 정한다(RPC-005 BR-29~32). 호스트와 내장 필터가 같은 판정을 쓰게 하려는 순수 계산이다.
/// 계약: <c>PlatformFilterStartChoice.Decide(ProtectionMode mode, StartDecision ldap, StartDecision rpc)</c>가 <c>PlatformFilterStartAction</c>을 돌려준다.
/// </summary>
public sealed class PlatformFilterStartChoiceTests
{
    // Scenario: RPC-005/S-63 두 잠금 판정과 보호 모드로 할 일을 정한다
    [Theory]
    [Trait("Scenario", "RPC-005/S-63")]
    [InlineData(ProtectionMode.Both, true, true, PlatformFilterStartAction.ApplyAndWatch)]
    [InlineData(ProtectionMode.Rpc, false, true, PlatformFilterStartAction.ApplyAndWatch)]
    [InlineData(ProtectionMode.Ldap, true, false, PlatformFilterStartAction.Clear)]
    [InlineData(ProtectionMode.Ldap, false, false, PlatformFilterStartAction.None)]
    [InlineData(ProtectionMode.Rpc, false, false, PlatformFilterStartAction.None)]
    [InlineData(ProtectionMode.Both, false, false, PlatformFilterStartAction.None)]
    [InlineData(ProtectionMode.Both, true, false, PlatformFilterStartAction.None)]
    public void Decide_ByModeAndBothGates_ChoosesTheAction(ProtectionMode mode, bool ldapPasses, bool rpcPasses, PlatformFilterStartAction expected)
    {
        // Given
        var ldap = Gate(ldapPasses);
        var rpc = Gate(rpcPasses);
        // When
        var action = PlatformFilterStartChoice.Decide(mode, ldap, rpc);
        // Then
        Assert.Equal(expected, action);
    }

    private static StartDecision Gate(bool passes) => passes ? new StartDecision(true, null, null) : new StartDecision(false, "거절", null);
}
