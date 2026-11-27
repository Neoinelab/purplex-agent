using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Service.Portal.Collectors;

/// <summary>목록 묻기의 결과를 메모리 목록과 로그로 남긴다(PORTAL-003 BR-47·BR-49·BR-62). 실패하면 목록은 비운다.</summary>
public sealed class CollectorListReport
{
    private const string FailedPrefix = "포털에서 Collector 목록을 받지 못했습니다: ";

    private readonly RunningCollectors _collectors;
    private readonly PortalReplies _replies;

    public CollectorListReport(RunningCollectors collectors, PortalReplies replies)
    {
        _collectors = collectors;
        _replies = replies;
    }

    public void Failed(string cause)
    {
        _collectors.Replace([]);
        _replies.Log.Warn(FailedPrefix + cause);
    }

    public void Succeeded(CollectorListResult result)
    {
        _collectors.Replace(result.Nodes);
        _replies.WriteAll(result.Logs);
    }
}
