using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Communication.Collector;

/// <summary>
/// 메시지를 만들 때마다 agent_ip를 원천에서 읽는다(COLL-001 BR-29). 원천은 포털 봉투와 같은 값을 돌려준다.
/// Core 빌더는 agent_ip를 생성자에서 받으므로 값이 바뀔 때만 빌더를 새로 만든다.
/// 한 번의 보내기(다음 노드로 넘기기 포함)는 메시지 하나를 쓰므로 message_id가 같다(BR-20).
/// </summary>
internal sealed class CollectorMessageMaker
{
    private readonly object _gate = new();
    private readonly CollectorOutputMode _mode;
    private readonly Func<string> _agentIp;
    private CollectorMessageBuilder? _builder;
    private string? _builderIp;

    public CollectorMessageMaker(CollectorOutputMode mode, Func<string> agentIp)
    {
        _mode = mode;
        _agentIp = agentIp;
    }

    public CollectorMessage Build(NormalizedEvent item)
    {
        var agentIp = _agentIp();
        CollectorMessageBuilder builder;
        lock (_gate)
        {
            if (_builder is null || !string.Equals(_builderIp, agentIp, StringComparison.Ordinal))
            {
                _builder = new CollectorMessageBuilder(_mode, agentIp);
                _builderIp = agentIp;
            }

            builder = _builder;
        }

        return builder.Build(item);
    }
}
