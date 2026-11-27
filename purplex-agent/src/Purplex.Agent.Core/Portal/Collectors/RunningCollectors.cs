namespace Purplex.Agent.Core.Portal.Collectors;

/// <summary>가장 최근에 받은 실행 중인 노드 목록(BR-62). 컨테이너의 싱글톤이고, 묻기가 실패하면 비운다.</summary>
public sealed class RunningCollectors
{
    private IReadOnlyList<CollectorNode> _nodes = [];

    public IReadOnlyList<CollectorNode> Nodes => Volatile.Read(ref _nodes);

    public void Replace(IReadOnlyList<CollectorNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        Volatile.Write(ref _nodes, nodes);
    }
}
