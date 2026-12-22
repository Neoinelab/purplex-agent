using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Service.Portal;

/// <summary>보내는 순간의 상태 사유와 숫자를 모은다(BR-47·BR-51·BR-53).</summary>
public sealed class PortalReportSource
{
    private readonly StatusReasons _reasons;
    private readonly PortalCounterSource _counters;
    private readonly ILogLevelControl _logLevel;

    public PortalReportSource(StatusReasons reasons, PortalCounterSource counters, ILogLevelControl logLevel)
    {
        _reasons = reasons;
        _counters = counters;
        _logLevel = logLevel;
    }

    public PortalReport Current() => new(_reasons.Current, _counters.Counts(), _counters.Pending, _logLevel.Current);
}
