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
    private readonly RpcLogGate? _rpcGate;
    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;
    private readonly string _eventLabel;
    private readonly Func<string, string> _show;

    /// <param name="eventLabel">경고 문구에서 이벤트를 부르는 말. RPC는 "RPC 이벤트"로 LDAP 경고와 구분한다.</param>
    public RulesetHashWatch(TimeProvider clock, IAgentLog log, string eventLabel = "이벤트")
    {
        _clock = clock;
        _log = log;
        _eventLabel = eventLabel;
        _show = hash => hash;
    }

    private RulesetHashWatch(TimeProvider clock, RpcLogGate gate)
    {
        _clock = clock;
        _rpcGate = gate;
        _log = gate.For(RpcLogKind.HashCheck);
        _eventLabel = "RPC 이벤트";
        _show = RpcInputText.Tidy;
    }

    /// <summary>RPC용. 줄에서 온 해시를 다듬어 경고에 넣고, 경고는 종류 전체로 60초에 한 번만 남긴다(BR-66, BR-67).</summary>
    public static RulesetHashWatch ForRpc(TimeProvider clock, RpcLogGate gate) => new(clock, gate);

    /// <summary>경고를 남긴 해시를 기억하는 표의 항목 수(최근 문서 목록은 세지 않는다).</summary>
    public int RememberedHashCount
    {
        get
        {
            lock (_gate)
            {
                return _lastWarned.Count;
            }
        }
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
            if (_recent.Contains(eventRulesetHash))
            {
                return;
            }

            if (_rpcGate is not null)
            {
                WarnThroughGate(_rpcGate, eventRulesetHash);
                return;
            }

            if (ShouldWarn(eventRulesetHash))
            {
                _log.Warning(WarningText(eventRulesetHash));
            }
        }
    }

    private string WarningText(string hash) => $"{_eventLabel}의 규칙 묶음 해시가 최근 문서와 다릅니다 ({_show(hash)})";

    // 제한은 게이트가 정한다. 남긴 경우에만 표에 넣어 표가 많아야 한 개이고, 못 남긴 건은 게이트가 센다.
    private void WarnThroughGate(RpcLogGate gate, string hash)
    {
        if (!gate.TryWarn(RpcLogKind.HashCheck, WarningText(hash)))
        {
            return;
        }

        _lastWarned.Clear();
        _lastWarned[hash] = _clock.GetUtcNow();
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
