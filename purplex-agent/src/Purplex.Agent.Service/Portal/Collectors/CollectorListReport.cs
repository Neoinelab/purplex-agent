using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Service.Portal.Collectors;

/// <summary>
/// 목록 묻기의 결과를 메모리 목록과 로그로 남긴다(PORTAL-003 BR-47·BR-49·BR-62). 실패하면 목록은 비운다.
/// 정보·경고 줄은 묻기 한 번의 묶음에 모아 앞 묻기와 같으면 버린다(COLL-001 BR-39). 디버그 줄은 묶지 않는다.
/// </summary>
public sealed class CollectorListReport
{
    private const string FailedPrefix = "포털에서 Collector 목록을 받지 못했습니다: ";

    private readonly RunningCollectors _collectors;
    private readonly CollectorLogBatch _batch;
    private readonly PortalLogger _debug;

    public CollectorListReport(RunningCollectors collectors, CollectorLogBatch batch, PortalLogger debug)
    {
        _collectors = collectors;
        _batch = batch;
        _debug = debug;
    }

    public void Failed(string cause)
    {
        _collectors.Replace([]);
        _batch.Warning(FailedPrefix + cause);
    }

    public void Succeeded(CollectorListResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        _collectors.Replace(result.Nodes);
        foreach (var entry in result.Logs)
        {
            switch (entry.Severity)
            {
                case PortalLogSeverity.Debug:
                    _debug.Debug(entry.Text);
                    break;
                case PortalLogSeverity.Information:
                    _batch.Information(entry.Text);
                    break;
                default:
                    _batch.Warning(entry.Text);
                    break;
            }
        }
    }
}
