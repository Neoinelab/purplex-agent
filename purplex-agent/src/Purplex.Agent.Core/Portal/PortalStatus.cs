using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Portal;

/// <summary>heartbeat·health의 status와 message 한 쌍.</summary>
internal sealed record PortalStatus(string Status, string Message)
{
    /// <summary>상태 사유 목록에서 만든다(PORTAL-004 BR-13·BR-53). 경고 사유와 규칙 갱신 실패만 있으면 warn, 그 밖의 사유가 있으면 fail이고 글자는 <c>; </c>로 잇는다.</summary>
    public static PortalStatus From(IReadOnlyList<string> reasons)
    {
        ArgumentNullException.ThrowIfNull(reasons);
        if (reasons.Count == 0)
        {
            return new PortalStatus("running", string.Empty);
        }

        var status = reasons.All(IsWarning) ? "warn" : "fail";
        return new PortalStatus(status, string.Join("; ", reasons.Select(RuleFailureTexts.Describe)));
    }

    private static bool IsWarning(string reason) => ApplyWarningTexts.IsWarning(reason) || RuleFailureTexts.IsRuleFailure(reason);

    /// <summary>상태 사유가 있어도 종료 heartbeat는 늘 이 글자다(BR-47).</summary>
    public static PortalStatus Off { get; } = new("off", "graceful shutdown");
}
