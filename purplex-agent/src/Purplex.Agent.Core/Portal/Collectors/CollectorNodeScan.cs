using System.Globalization;
using System.Text.Json;

namespace Purplex.Agent.Core.Portal.Collectors;

/// <summary>노드를 앞에서부터 보며 노드와 경고를 모은다. 경고는 노드 20개까지만 남기고 나머지는 개수로만 알린다.</summary>
internal sealed class CollectorNodeScan
{
    private const int MaxNodeWarnings = 20;
    private readonly List<CollectorNode> _nodes = [];
    private readonly List<PortalLogEntry> _warnings = [];
    private int _skipped;

    public IReadOnlyList<CollectorNode> Nodes => _nodes;

    public void Add(int position, JsonElement element)
    {
        var verdict = CollectorNodeCheck.Judge(element);
        if (verdict.Node is { } node)
        {
            _nodes.Add(node);
        }
        else if (verdict.Problem is { } problem)
        {
            Warn(problem.Text(position, verdict.Id));
        }
    }

    public IReadOnlyList<PortalLogEntry> Finish(int received)
    {
        var tail = _skipped > 0 ? $" (건너뛴 노드 {_skipped.ToString(CultureInfo.InvariantCulture)}개)" : string.Empty;
        var summary = _nodes.Count == 0
            ? new PortalLogEntry(PortalLogSeverity.Warning, $"실행 중(RUNNING)인 Collector가 없습니다 (받은 노드 {received.ToString(CultureInfo.InvariantCulture)}개){tail}")
            : new PortalLogEntry(PortalLogSeverity.Information, $"Collector 목록을 받았습니다: 실행 중 {_nodes.Count.ToString(CultureInfo.InvariantCulture)}개 ({string.Join(", ", _nodes.Select(node => $"{node.Ip}:{node.GrpcPort.ToString(CultureInfo.InvariantCulture)}"))}){tail}");
        return [.. _warnings, summary];
    }

    private void Warn(string text)
    {
        if (_warnings.Count >= MaxNodeWarnings)
        {
            _skipped++;
            return;
        }

        _warnings.Add(new PortalLogEntry(PortalLogSeverity.Warning, text));
    }
}
