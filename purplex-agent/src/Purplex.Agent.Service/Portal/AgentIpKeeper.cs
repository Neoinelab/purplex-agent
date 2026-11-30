using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>
/// 포털 봉투의 agentIp와 Collector 메시지의 agent_ip가 함께 쓰는 값(PORTAL-001 BR-29, COLL-001 BR-29). 같은 계산을 한 곳에서만 한다.
/// 포털 세션을 열 때마다 새로 구하고, Collector는 마지막으로 구한 값을 읽는다. 세션이 아직 없으면 처음 읽을 때 한 번 구한다.
/// </summary>
public sealed class AgentIpKeeper
{
    private readonly PortalOptions _options;
    private readonly IAgentIpSource _source;
    private string? _latest;

    public AgentIpKeeper(PortalOptions options, IAgentIpSource source)
    {
        _options = options;
        _source = source;
    }

    /// <summary>마지막으로 구한 값. 아직 구한 적이 없으면 지금 구하되, 그사이 세션이 구한 값이 있으면 덮지 않는다(S-76).</summary>
    public string Latest
    {
        get
        {
            var known = Volatile.Read(ref _latest);
            if (known is not null)
            {
                return known;
            }

            var first = _source.Local(_options.Host);
            return Interlocked.CompareExchange(ref _latest, first, null) ?? first;
        }
    }

    /// <summary>값을 새로 구해 기억한다. 포털 세션을 열 때 부른다.</summary>
    public string Refresh()
    {
        var value = _source.Local(_options.Host);
        Volatile.Write(ref _latest, value);
        return value;
    }
}
