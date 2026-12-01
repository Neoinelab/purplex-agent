namespace Purplex.Agent.Core.Enrichment;

/// <summary>DN(대소문자 무시)마다 조회 결과를 60초 동안 기억한다. 10,000개를 넘으면 먼저 기억한 것부터 버린다(PIPE-001 BR-54).</summary>
internal sealed class DirectoryAnswerCache
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);
    private const int Capacity = 10_000;

    private readonly Dictionary<string, LinkedListNode<Remembered>> _byDn = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<Remembered> _order = new();

    /// <summary>기억한 답이 있고, 하위 개수가 필요하면 그것까지 센 답일 때만 참이다.</summary>
    public bool TryGet(DirectoryQuery query, DateTimeOffset now, out DirectoryAnswer answer)
    {
        answer = DirectoryAnswer.Missing;
        if (!_byDn.TryGetValue(query.Dn, out var node))
        {
            return false;
        }

        var remembered = node.Value;
        if (now - remembered.At >= Lifetime)
        {
            Forget(node);
            return false;
        }

        if (query.CountChildren && !remembered.CountedChildren && remembered.Answer.Found)
        {
            return false;
        }

        answer = remembered.Answer;
        return true;
    }

    public void Store(DirectoryQuery query, DirectoryAnswer answer, DateTimeOffset now)
    {
        if (_byDn.TryGetValue(query.Dn, out var old))
        {
            Forget(old);
        }

        if (_order.Count >= Capacity && _order.First is { } oldest)
        {
            Forget(oldest);
        }

        _byDn[query.Dn] = _order.AddLast(new Remembered(query.Dn, answer, query.CountChildren, now));
    }

    private void Forget(LinkedListNode<Remembered> node)
    {
        _order.Remove(node);
        _byDn.Remove(node.Value.Dn);
    }

    private sealed record Remembered(string Dn, DirectoryAnswer Answer, bool CountedChildren, DateTimeOffset At);
}
