namespace Purplex.Agent.Core.Portal;

/// <summary>heartbeat·health의 status와 message 한 쌍.</summary>
internal sealed record PortalStatus(string Status, string Message)
{
    /// <summary>상태 사유 목록에서 만든다(BR-47). 사유가 없으면 running, 있으면 fail과 <c>; </c>로 이은 사유다.</summary>
    public static PortalStatus From(IReadOnlyList<string> reasons)
    {
        ArgumentNullException.ThrowIfNull(reasons);
        return reasons.Count == 0 ? new PortalStatus("running", string.Empty) : new PortalStatus("fail", string.Join("; ", reasons));
    }

    /// <summary>상태 사유가 있어도 종료 heartbeat는 늘 이 글자다(BR-47).</summary>
    public static PortalStatus Off { get; } = new("off", "graceful shutdown");
}
