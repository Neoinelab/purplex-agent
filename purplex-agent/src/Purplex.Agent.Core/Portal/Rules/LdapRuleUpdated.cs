using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>
/// LDAP <c>ruleUpdated</c>의 지금 조건(PORTAL-004 BR-23의 1·3번). 적용 이력은 파일에 남은 과거의 기록이라,
/// DLL이 이벤트 파이프에 연결돼 있지 않으면 지금 LSASS에 있는지 알 수 없어 거짓이다.
/// </summary>
public static class LdapRuleUpdated
{
    public static bool Judge(bool appliedByDll, LdapApplySnapshot apply)
    {
        ArgumentNullException.ThrowIfNull(apply);
        return appliedByDll && apply.Connected;
    }
}
