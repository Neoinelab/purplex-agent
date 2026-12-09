namespace Purplex.Agent.Core.RpcInjection;

/// <summary>시도 기록의 한 순간.</summary>
public sealed class RpcAttemptSnapshot
{
    private readonly IReadOnlyDictionary<long, RpcAttemptEntry> _entries;

    internal RpcAttemptSnapshot(IReadOnlyDictionary<long, RpcAttemptEntry> entries) => _entries = entries;

    /// <summary>시도했거나 건너뛰었거나 해제를 보고한 프로세스 전부. 조사 결과가 없을 때의 재료다(PORTAL-004 BR-39).</summary>
    public IReadOnlyList<RpcAttemptEntry> Recorded => [.. _entries.Values];

    public RpcAttemptEntry? Find(long processId, long creationTime) =>
        _entries.TryGetValue(processId, out var entry) && entry.CreationTime == creationTime ? entry : null;
}

/// <summary>
/// RPC 프로세스마다의 주입 시도 수와 마지막 결과. 서비스를 다시 시작하면 사라진다.
/// 주입 작업, 적용 보고 처리, 조사, 조회가 함께 쓰므로 잠금으로 지킨다.
/// </summary>
public sealed class RpcAttemptLedger
{
    // 파이프는 SYSTEM이 아닌 서비스도 접속하므로 시도한 적 없는 PID의 해제 보고는 개수와 길이를 묶는다.
    private const int ReleaseLimit = 1024;
    private const int ReasonUnits = 1024;

    private readonly object _gate = new();
    private readonly Dictionary<long, RpcAttemptEntry> _entries = [];
    private readonly Dictionary<long, RpcRelease> _released = [];
    private readonly HashSet<long> _givenUp = [];

    public RpcAttemptSnapshot Snapshot
    {
        get
        {
            lock (_gate)
            {
                var entries = _entries.ToDictionary(pair => pair.Key, pair => WithRelease(pair.Key, pair.Value));
                foreach (var (processId, release) in _released)
                {
                    entries.TryAdd(processId, WithRelease(processId, new RpcAttemptEntry { Process = release.Process }));
                }

                return new RpcAttemptSnapshot(entries);
            }
        }
    }

    /// <summary>시도를 시작한다. 앞 시도의 해제 이유는 이번 시도의 것이 아니다.</summary>
    public void Begin(long processId)
    {
        lock (_gate)
        {
            _released.Remove(processId);
        }
    }

    public void Record(RpcAttemptEnd end)
    {
        ArgumentNullException.ThrowIfNull(end);
        lock (_gate)
        {
            var processId = end.Process.ProcessId;
            var previous = Same(processId, end.CreationTime);
            if (previous is null)
            {
                _givenUp.Remove(processId);
            }

            _entries[processId] = new RpcAttemptEntry
            {
                Process = end.Process,
                CreationTime = end.CreationTime,
                Attempts = (previous?.Attempts ?? 0) + 1,
                Last = end,
            };
        }
    }

    /// <summary>시도하지 않고 건너뛰었다. 처음 정한 시각을 남긴다.</summary>
    public void Skipped(RpcAttemptEnd skipped)
    {
        ArgumentNullException.ThrowIfNull(skipped);
        lock (_gate)
        {
            var processId = skipped.Process.ProcessId;
            if (Same(processId, skipped.CreationTime) is null)
            {
                _entries[processId] = new RpcAttemptEntry
                {
                    Process = skipped.Process,
                    CreationTime = skipped.CreationTime,
                    SkippedAt = skipped.EndedAt,
                };
            }
        }
    }

    public void Released(RpcRelease release)
    {
        ArgumentNullException.ThrowIfNull(release);
        var processId = release.Process.ProcessId;
        lock (_gate)
        {
            if (_entries.ContainsKey(processId) || _released.ContainsKey(processId) || _released.Count < ReleaseLimit)
            {
                _released[processId] = release.Reason.Length > ReasonUnits ? release with { Reason = release.Reason[..ReasonUnits] } : release;
            }
        }
    }

    public RpcAttemptEntry? Find(long processId, long creationTime)
    {
        lock (_gate)
        {
            return Same(processId, creationTime) is { } entry ? WithRelease(processId, entry) : null;
        }
    }

    /// <summary>더 시도하지 않는다는 경고를 프로세스마다 한 번만 남기게 한다. 처음이면 true.</summary>
    public bool GiveUp(long processId)
    {
        lock (_gate)
        {
            return _givenUp.Add(processId);
        }
    }

    private RpcAttemptEntry? Same(long processId, long creationTime) =>
        _entries.TryGetValue(processId, out var entry) && entry.CreationTime == creationTime ? entry : null;

    private RpcAttemptEntry WithRelease(long processId, RpcAttemptEntry entry) =>
        _released.GetValueOrDefault(processId) is { } release
            ? entry with { ReleaseReason = release.Reason, ReleasedAt = release.At }
            : entry;
}
