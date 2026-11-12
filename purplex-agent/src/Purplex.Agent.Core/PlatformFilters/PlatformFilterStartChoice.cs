using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>서비스 시작 때 내장 필터가 할 일.</summary>
public enum PlatformFilterStartAction
{
    None,
    ApplyAndWatch,
    Clear,
}

/// <summary>
/// 두 안전 잠금 판정과 보호 모드로 내장 필터의 시작 동작을 한 곳에서 정한다(RPC-005 BR-29~32).
/// 호스트 조립과 내장 필터 서비스가 따로 판정하면 어긋날 수 있어 같은 계산을 쓰게 한다.
/// </summary>
public static class PlatformFilterStartChoice
{
    public static PlatformFilterStartAction Decide(ProtectionMode mode, StartDecision ldap, StartDecision rpc)
    {
        ArgumentNullException.ThrowIfNull(ldap);
        ArgumentNullException.ThrowIfNull(rpc);
        if (rpc.ShouldStart)
        {
            return PlatformFilterStartAction.ApplyAndWatch;
        }

        // RPC 보호를 끈 Ldap 모드에서만 남은 필터를 치운다. 잠금을 통과하지 못한 곳(개발 PC)에서는 Windows를 건드리지 않는다.
        return mode == ProtectionMode.Ldap && ldap.ShouldStart ? PlatformFilterStartAction.Clear : PlatformFilterStartAction.None;
    }
}
