using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Health;

/// <summary>에이전트가 공유 메모리에 쓴 규칙 문서의 요약. 버전이 없으면 빈 글자다(BR-19).</summary>
public sealed record PublishedRuleSet(int RuleCount, string Version, DateTimeOffset WrittenAt);

/// <summary>채널마다 마지막으로 쓴 규칙 문서를 기억한다. 쓰는 곳과 상태 판정이 다른 스레드라 잠금으로 보호한다.</summary>
public sealed class PublishedRuleLedger
{
    private readonly object _gate = new();
    private readonly Dictionary<EventOrigin, PublishedRuleSet> _latest = [];

    public void Record(EventOrigin channel, PublishedRuleSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        lock (_gate)
        {
            _latest[channel] = set;
        }
    }

    public PublishedRuleSet? Read(EventOrigin channel)
    {
        lock (_gate)
        {
            return _latest.GetValueOrDefault(channel);
        }
    }
}
