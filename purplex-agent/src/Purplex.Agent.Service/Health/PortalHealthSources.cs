using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Service.Portal;

namespace Purplex.Agent.Service.Health;

/// <summary>상태 정보의 다섯 숫자를 포털 heartbeat와 같은 원천에서 읽는다(HEALTH-001 BR-16).</summary>
public sealed class PortalCountReader : IPortalCountReader
{
    private readonly PortalCounterSource _counters;

    public PortalCountReader(PortalCounterSource counters)
    {
        _counters = counters;
    }

    public PortalCounts Read() => _counters.Counts();
}

/// <summary>포털 연결이 열려 있고 handshake를 마쳤는지. 세션은 handshake가 끝난 뒤에 열리므로 살아 있는 세션이 있으면 연결된 것이다(BR-20).</summary>
public sealed class PortalLinkState : IPortalLinkState
{
    private readonly PortalSessionHolder _holder;

    public PortalLinkState(PortalSessionHolder holder)
    {
        _holder = holder;
    }

    public bool Connected => _holder.Current is { IsAlive: true };
}
