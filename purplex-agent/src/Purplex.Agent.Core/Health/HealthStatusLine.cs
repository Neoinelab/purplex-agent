using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Health;

/// <summary>상태와 메시지 한 쌍(BR-2). 포털 heartbeat와 같은 규칙 하나를 쓰므로 만드는 곳을 새로 두지 않는다.</summary>
public sealed record HealthStatusLine(string Status, string Message)
{
    public static HealthStatusLine Off { get; } = new("off", "graceful shutdown");

    public static HealthStatusLine From(IReadOnlyList<string> reasons)
    {
        var line = PortalStatus.From(reasons);
        return new HealthStatusLine(line.Status, line.Message);
    }
}
