using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// 이벤트의 규칙 묶음 해시가 최근 쓴 문서 3개 중 하나인지 본다(BR-86). 아니면 경고만 남기고 이벤트는 막지 않는다.
/// 같은 해시의 경고는 60초에 한 번이다. 경고에 DN·Filter를 넣지 않는다.
/// </summary>
public sealed class RulesetHashWatch
{
    private const int RecentLimit = 3;
    private static readonly TimeSpan WarnInterval = TimeSpan.FromSeconds(60);

    private readonly object _gate = new();
    private readonly List<string> _recent = [];
    private readonly Dictionary<string, DateTimeOffset> _lastWarned = new(StringComparer.Ordinal);
    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;

    public RulesetHashWatch(TimeProvider clock, IAgentLog log)
    {
        _clock = clock;
        _log = log;
    }

    public void Remember(string rulesetHash)
    {
        lock (_gate)
        {
            _recent.Remove(rulesetHash);
            _recent.Add(rulesetHash);
            if (_recent.Count > RecentLimit)
            {
                _recent.RemoveAt(0);
            }
        }
    }

    public void Check(string eventRulesetHash)
    {
        if (eventRulesetHash.Length == 0)
        {
            return;
        }

        lock (_gate)
        {
            if (_recent.Contains(eventRulesetHash) || !ShouldWarn(eventRulesetHash))
            {
                return;
            }

            _log.Warning($"이벤트의 규칙 묶음 해시가 최근 문서와 다릅니다 ({eventRulesetHash})");
        }
    }

    private bool ShouldWarn(string hash)
    {
        var now = _clock.GetUtcNow();
        if (_lastWarned.TryGetValue(hash, out var last) && now - last < WarnInterval)
        {
            return false;
        }

        // 해시가 계속 바뀌어도 표가 커지지 않게 오래된 항목을 비운다.
        foreach (var stale in _lastWarned.Where(pair => now - pair.Value >= WarnInterval).Select(pair => pair.Key).ToList())
        {
            _lastWarned.Remove(stale);
        }

        _lastWarned[hash] = now;
        return true;
    }
}
