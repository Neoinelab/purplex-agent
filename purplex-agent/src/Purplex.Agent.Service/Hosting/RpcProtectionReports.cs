using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Hosting;

/// <summary>적용 추적과 중요 대상의 실제 PID에 묶인 안정 시간 보고를 같은 입구에서 전달한다.</summary>
public sealed class RpcProtectionReports : IRpcReportHandler
{
    private readonly RpcApplyTracker _tracker;
    private readonly LsassInjectionCoordinator _coordinator;

    public RpcProtectionReports(RpcApplyTracker tracker, LsassInjectionCoordinator coordinator)
    {
        _tracker = tracker;
        _coordinator = coordinator;
    }

    public void HandleReport(RpcEventEntry entry)
    {
        _tracker.HandleReport(entry);
        if (entry.Operation == "protection_added")
        {
            _coordinator.ReportRpcProtection(entry.ProcessId, true);
        }
        else if (entry.Operation is "config_updated" or "config_rejected")
        {
            _coordinator.ReportRpcConnection(entry.ProcessId);
        }
        else if (entry.Operation == "protection_removed")
        {
            _coordinator.ReportRpcProtection(entry.ProcessId, false);
        }
    }
}
