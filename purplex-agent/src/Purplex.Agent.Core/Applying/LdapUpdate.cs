using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Applying;

/// <summary>
/// 갱신 한 번(PORTAL-004 2절): 문서 하나의 처음 쓰기와 다시 쓰기가 쓴 일련번호, 그리고 보고를 기다리는 시간.
/// <see cref="ApplyTracker"/>의 잠금 안에서만 쓴다.
/// </summary>
internal sealed class LdapUpdate
{
    public const int MaxRewrites = 3;

    private readonly List<ulong> _sequences;
    private DateTimeOffset? _timerStart;
    private int _rewrites;

    public LdapUpdate(PendingDocument first, DateTimeOffset startedAt)
    {
        Document = first.Document;
        Origin = first.Origin;
        StartedAt = startedAt;
        _sequences = [first.Sequence];
    }

    public HookDocument Document { get; }

    public ApplyOrigin Origin { get; }

    /// <summary>처음 쓴 시각.</summary>
    public DateTimeOffset StartedAt { get; }

    public IReadOnlyList<ulong> Sequences => _sequences;

    public ulong FirstSequence => _sequences[0];

    public ulong LastSequence => _sequences[^1];

    /// <summary>공유 메모리에 성공한 쓰기 수.</summary>
    public int Writes => _sequences.Count;

    public bool CanRewrite => _rewrites < MaxRewrites;

    public PendingDocument Pending => new(LastSequence, Document, Origin);

    public bool Includes(ulong sequence) => _sequences.Contains(sequence);

    public void Written(ulong sequence) => _sequences.Add(sequence);

    /// <summary>DLL이 연결된 때부터 잰다. 끊겼다 다시 연결되면 다시 쓰기 수도 처음부터 센다(BR-4).</summary>
    public void Connected(DateTimeOffset now)
    {
        if (_timerStart is null)
        {
            _timerStart = now;
            _rewrites = 0;
        }
    }

    public void Disconnected() => _timerStart = null;

    public bool IsDue(DateTimeOffset now, TimeSpan wait) => _timerStart is { } start && now - start >= wait;

    /// <summary>다시 쓰기 한 번을 세고(쓰기가 실패해도 센다, BR-7) 다음 기다림을 시작한다. 이번이 몇 번째인지 돌려준다.</summary>
    public int CountRewrite(DateTimeOffset now)
    {
        _timerStart = now;
        return ++_rewrites;
    }
}
