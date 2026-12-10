using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Applying;

/// <summary>
/// 상태 사유 가운데 규칙 갱신 실패를 가려낸다(PORTAL-004 BR-53). 규칙 갱신 실패는 보호가 도는 채로 새 규칙만 못 올린 것이라 warn이다.
/// 보호를 시작하지 못한 사유는 같은 머리말을 쓰더라도 여기에 넣지 않는다.
/// </summary>
public static class RuleFailureTexts
{
    private const string Label = "규칙 갱신 실패: ";

    public static bool IsRuleFailure(string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        return reason == ApplyWarningTexts.NoResponse || (IsRuleReason(reason) && !IsNotStarted(reason));
    }

    /// <summary>heartbeat message에 적는 글자. 규칙 갱신 실패에는 표시를 붙인다.</summary>
    public static string Describe(string reason) => IsRuleFailure(reason) ? Label + reason : reason;

    private static bool IsRuleReason(string reason) =>
        Starts(reason, "LDAP rules not applied by hook: ") || Starts(reason, "RPC rules not applied by hook: ")
        || Starts(reason, "LDAP rules file invalid: ") || Starts(reason, "RPC rules file invalid: ")
        || Starts(reason, "RPC platform filters ");

    // 보호를 시작하지 못한 원인은 규칙 갱신 실패가 아니라 주입 실패다.
    private static bool IsNotStarted(string reason) =>
        Has(reason, "시작 경로 오류") || Has(reason, "실행 계정이 SYSTEM이 아닙니다") || Has(reason, InjectionReasons.OffsetsFailure);

    private static bool Starts(string reason, string prefix) => reason.StartsWith(prefix, StringComparison.Ordinal);

    private static bool Has(string reason, string cause) => reason.Contains(cause, StringComparison.Ordinal);
}
