using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Collector;

public sealed record CollectorChannelSetup(CollectorChannel Channel, int InitialPauseSec, int MaxPauseSec);

/// <summary>이벤트 하나가 시도할 노드 순서. 비었으면 EmptyCause가 C9(대상 없음) 또는 C10(모두 쉬는 중)이다.</summary>
public sealed record CollectorAttemptPlan(IReadOnlyList<string> Addresses, string? EmptyCause);

/// <summary>
/// 채널 하나의 라운드 로빈, 노드 쉬는 시간, 노드별 연속 실패 수, 상태 사유(COLL-001 BR-44~BR-49, BR-54~BR-56). 네트워크는 쓰지 않는다.
/// 쉬는 시간은 죽은 노드에 이벤트마다 연결을 시도해 시간을 버리지 않으려는 것이다. L403·L404를 남긴다.
/// </summary>
public sealed class CollectorChannelBook
{
    private const int ReasonThreshold = 3;

    private readonly object _gate = new();
    private readonly CollectorChannelSetup _setup;
    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;
    private readonly CollectorPauseRule _pause;
    private readonly Dictionary<string, CollectorNodeTrouble> _troubles = new(StringComparer.Ordinal);
    private IReadOnlyList<string> _targets = [];
    private long _turn;
    private int _noTargetFailures;
    private string? _lastCause;

    public CollectorChannelBook(CollectorChannelSetup setup, TimeProvider clock, IAgentLog log)
    {
        _setup = setup;
        _clock = clock;
        _log = log;
        _pause = new CollectorPauseRule(setup.InitialPauseSec, setup.MaxPauseSec);
    }

    /// <summary>
    /// 모든 대상 노드가 함께 넘긴 연속 실패 수, 곧 노드별 연속 실패 수 가운데 가장 작은 값.
    /// 대상이 없으면 보낼 곳이 없어 시도하지 못한 수다.
    /// </summary>
    public int ConsecutiveFailures
    {
        get { lock (_gate) { return SharedFailures(); } }
    }

    /// <summary>모든 대상 노드가 연속 3번 이상 실패했으면 가장 최근 원인을 담은 사유, 아니면 null(BR-55).</summary>
    public string? StatusReason
    {
        get
        {
            lock (_gate)
            {
                return SharedFailures() >= ReasonThreshold
                    ? $"Collector disconnected after 3 consecutive attempts: {CollectorChannelName.Of(_setup.Channel)} - {_lastCause}"
                    : null;
            }
        }
    }

    /// <summary>남는 주소의 쉬는 시간은 그대로 두고, 빠진 주소의 기록은 지운다.</summary>
    public void UseTargets(IReadOnlyList<string> addresses)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        lock (_gate)
        {
            _targets = [.. addresses];
            if (_targets.Count > 0)
            {
                _noTargetFailures = 0;
            }

            foreach (var gone in _troubles.Keys.Where(address => !_targets.Contains(address, StringComparer.Ordinal)).ToList())
            {
                _troubles.Remove(gone);
            }
        }
    }

    /// <summary>
    /// k번째 이벤트는 k mod n번째 노드부터 돌며 쉬는 노드를 건너뛴다(BR-44). 대상이 없으면 시도 한 번으로 센다.
    /// 모두 쉬는 중이면 시도가 없으므로 세지 않는다(BR-54).
    /// </summary>
    public CollectorAttemptPlan NextPlan()
    {
        lock (_gate)
        {
            if (_targets.Count == 0)
            {
                _noTargetFailures++;
                _lastCause = CollectorCause.NoTargets;
                return new CollectorAttemptPlan([], CollectorCause.NoTargets);
            }

            var start = (int)(_turn++ % _targets.Count);
            var now = _clock.GetUtcNow();
            var order = Enumerable.Range(0, _targets.Count)
                .Select(offset => _targets[(start + offset) % _targets.Count])
                .Where(address => !_troubles.TryGetValue(address, out var trouble) || trouble.PausedUntil <= now)
                .ToList();
            return new CollectorAttemptPlan(order, order.Count == 0 ? CollectorCause.AllPaused : null);
        }
    }

    public void Failed(string address, string cause)
    {
        bool announce;
        lock (_gate)
        {
            _lastCause = cause;
            var before = _troubles.GetValueOrDefault(address);
            var failures = (before?.Failures ?? 0) + 1;
            _troubles[address] = new CollectorNodeTrouble(failures, cause, _clock.GetUtcNow() + _pause.After(failures));
            announce = before is null || !string.Equals(before.Cause, cause, StringComparison.Ordinal);
        }

        if (announce)
        {
            _log.Warning(CollectorLogText.SendFailed(_setup.Channel, address, cause));
        }
    }

    public void Succeeded(string address)
    {
        bool recovered;
        lock (_gate)
        {
            _noTargetFailures = 0;
            recovered = _troubles.Remove(address);
        }

        if (recovered)
        {
            _log.Information(CollectorLogText.SendResumed(_setup.Channel, address));
        }
    }

    /// <summary>실패 기록이 있는 노드가 다시 고를 수 있게 되는 시각. 실패 기록이 없으면 null.</summary>
    public DateTimeOffset? PausedUntil(string address)
    {
        lock (_gate)
        {
            return _troubles.TryGetValue(address, out var trouble) ? trouble.PausedUntil : null;
        }
    }

    private int SharedFailures() => _targets.Count == 0
        ? _noTargetFailures
        : _targets.Min(address => _troubles.GetValueOrDefault(address)?.Failures ?? 0);
}
