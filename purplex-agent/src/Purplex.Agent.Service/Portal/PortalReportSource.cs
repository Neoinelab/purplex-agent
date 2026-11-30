using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>보내는 순간의 상태 사유와 숫자를 모은다(BR-47·BR-51·BR-53).</summary>
public sealed class PortalReportSource
{
    private readonly StatusReasons _reasons;
    private readonly PortalCounterSource _counters;

    public PortalReportSource(StatusReasons reasons, PortalCounterSource counters)
    {
        _reasons = reasons;
        _counters = counters;
    }

    public PortalReport Current() => new(_reasons.Current, _counters.Counts(), _counters.Pending);
}
