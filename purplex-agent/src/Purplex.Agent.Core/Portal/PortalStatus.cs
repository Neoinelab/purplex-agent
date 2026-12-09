using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Portal;

/// <summary>heartbeat·health의 status와 message 한 쌍.</summary>
internal sealed record PortalStatus(string Status, string Message)
{
    /// <summary>상태 사유 목록에서 만든다(PORTAL-004 BR-13). 실패 사유가 하나라도 있으면 fail, 경고 사유만 있으면 warn이고 글자는 <c>; </c>로 잇는다.</summary>
    public static PortalStatus From(IReadOnlyList<string> reasons)
    {
        ArgumentNullException.ThrowIfNull(reasons);
        if (reasons.Count == 0)
        {
            return new PortalStatus("running", string.Empty);
        }

        var status = reasons.All(ApplyWarningTexts.IsWarning) ? "warn" : "fail";
        return new PortalStatus(status, string.Join("; ", reasons));
    }

    /// <summary>상태 사유가 있어도 종료 heartbeat는 늘 이 글자다(BR-47).</summary>
    public static PortalStatus Off { get; } = new("off", "graceful shutdown");
}
