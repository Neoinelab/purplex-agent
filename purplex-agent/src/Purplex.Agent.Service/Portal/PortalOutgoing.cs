using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>종료 때 보낼 메시지. 제거 중이면 unregister이다.</summary>
public sealed record PortalShutdownMessage(string Text, bool IsUnregister);

/// <summary>에이전트가 포털로 보내는 메시지를 보내는 순간의 값으로 만든다. 글자는 Core의 <see cref="PortalMessages"/>가 만든다.</summary>
public sealed class PortalOutgoing
{
    private readonly PortalReportSource _report;
    private readonly PortalUsageSampler _usage;
    private readonly IUninstallState _uninstall;

    public PortalOutgoing(PortalReportSource report, PortalUsageSampler usage, IUninstallState uninstall)
    {
        _report = report;
        _usage = usage;
        _uninstall = uninstall;
    }

    public string Heartbeat(PortalIdentity identity) => PortalMessages.Heartbeat(identity, _report.Current());

    public string Health(PortalIdentity identity) => PortalMessages.Health(identity, _report.Current(), _usage.Sample());

    public PortalShutdownMessage Shutdown(PortalIdentity identity) => _uninstall.IsUninstalling
        ? new PortalShutdownMessage(PortalMessages.Unregister(identity), true)
        : new PortalShutdownMessage(PortalMessages.ShutdownHeartbeat(identity, _report.Current()), false);
}
