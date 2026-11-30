using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Core.Collector;

/// <summary>
/// 찾은 목록: 포털이나 Collector에게서 마지막으로 성공해 받은 실행 중 노드(COLL-001 BR-33·BR-38). LDAP과 RPC가 함께 쓴다.
/// PORTAL-003의 "가장 최근 목록"(실패하면 비움)과 달리 실패해도 비우지 않는다.
/// </summary>
public sealed class FoundCollectors
{
    private readonly object _gate = new();
    private IReadOnlyList<CollectorNode> _nodes = [];

    /// <summary>목록을 바꿀 때마다 난다. 전송 대상이 비어 있는 채널은 이 신호로 바로 반영한다(BR-40).</summary>
    public event EventHandler? Changed;

    public IReadOnlyList<CollectorNode> Nodes
    {
        get
        {
            lock (_gate)
            {
                return _nodes;
            }
        }
    }

    public void Replace(IReadOnlyList<CollectorNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        lock (_gate)
        {
            _nodes = [.. nodes];
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
