using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Probing;

/// <summary>
/// 적용 보고와 비교할 injected 목록을 고른다(RPC-002 3.6절). 비교 대상은 직전 성공 조사에서도 injected였던 프로세스다(BR-23).
/// 판단을 부르면 안 되는 경우(직전 성공 조사 없음, 새 문서, 문서 없음)에는 null을 돌려준다.
/// </summary>
public sealed class InjectedComparison
{
    private HashSet<RpcProcess>? _previousInjected;
    private ulong? _previousSequence;

    /// <summary>조사가 실패하면 직전 injected 집합을 비우므로 다음 성공 조사도 비교하지 않는다(BR-35).</summary>
    public void Failed()
    {
        _previousInjected = null;
        _previousSequence = null;
    }

    /// <summary>
    /// 성공한 조사 하나를 넣고 비교 대상을 돌려준다. null은 "판단을 부르지 않음"이다.
    /// 이번 injected 집합과 현재 문서 일련번호는 비교 여부와 상관없이 기억한다(BR-25, BR-35).
    /// </summary>
    public IReadOnlyList<RpcProcess>? Compare(IReadOnlyList<RpcProcess> injected, RpcPublishedDocument? current)
    {
        var previous = _previousInjected;
        var previousSequence = _previousSequence;
        _previousInjected = new HashSet<RpcProcess>(injected, ProcessIdentityComparer.Instance);
        _previousSequence = current?.Sequence;

        if (previous is null || current is null || previousSequence != current.Sequence)
        {
            return null;
        }

        return [.. injected.Where(previous.Contains)];
    }
}
