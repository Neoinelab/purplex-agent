namespace Purplex.Agent.Core.Applying;

/// <summary>
/// 경고 사유의 글자(PORTAL-004 BR-11, AGT-002 BR-19). 상태 규칙은 사유 글자만 받으므로, 실패 사유와 가르는 기준을 여기 한 곳에 둔다.
/// </summary>
public static class ApplyWarningTexts
{
    private const string Prefix = "LDAP rule config not updated: ";

    public const string Waiting = Prefix + NotAppliedReasons.Waiting;

    public const string NoResponse = Prefix + NotAppliedReasons.NoResponse;

    /// <summary>뒤에 이름 목록이 붙는다(AGT-002 BR-17).</summary>
    public const string GroupSidPrefix = "LDAP group SID not resolved: ";

    public static bool IsWarning(string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        return reason is Waiting or NoResponse || reason.StartsWith(GroupSidPrefix, StringComparison.Ordinal);
    }
}
