using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>
/// 지금 열려 있는 연결을 만들고 들고 있다. heartbeat 루프가 읽고 연결 관리 루프만 바꾼다(BR-20).
/// 서비스가 시작할 때 만들어져 그 시각을 startedAt으로 쓰고(BR-43), agentIp는 연결마다 한 번 구한다(BR-29).
/// </summary>
public sealed class PortalSessionHolder
{
    private readonly PortalOptions _options;
    private readonly IAgentIpSource _ip;
    private readonly TimeProvider _clock;
    private readonly string _startedAt;
    private PortalSession? _current;

    public PortalSessionHolder(PortalOptions options, IAgentIpSource ip, TimeProvider clock)
    {
        _options = options;
        _ip = ip;
        _clock = clock;
        _startedAt = PortalTimestamp.StartedAt(clock.GetUtcNow());
    }

    public PortalSession? Current => Volatile.Read(ref _current);

    /// <summary>세션이 끝나 지워질 때 알린다. 재연결 대기가 이미 시작된 뒤에 불린다.</summary>
    public event Action<PortalSession>? Ended;

    public PortalSession Open(IPortalConnection connection)
    {
        var identity = new PortalIdentity(_options.AgentId, _ip.Local(_options.Host), _startedAt);
        var session = new PortalSession(connection, identity, _clock);
        Volatile.Write(ref _current, session);
        return session;
    }

    public void Clear()
    {
        var ended = Interlocked.Exchange(ref _current, null);
        if (ended is not null)
        {
            Ended?.Invoke(ended);
        }
    }
}
