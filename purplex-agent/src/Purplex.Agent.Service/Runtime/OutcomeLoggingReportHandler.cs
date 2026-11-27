using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Service.Runtime;

/// <summary>적용 보고를 처리한 결과에 되돌리지 못한 일이 있으면 경고로 남기고(LDAP-002 BR-69), 결과를 기다리는 배포 처리에도 전한다(PORTAL-002 BR-12).</summary>
public sealed class OutcomeLoggingReportHandler : IApplyReportHandler
{
    private readonly ApplyTracker _tracker;
    private readonly ApplyOutcomeLogger _logger;
    private readonly ApplyOutcomeRelay _relay;

    public OutcomeLoggingReportHandler(ApplyTracker tracker, ApplyOutcomeLogger logger, ApplyOutcomeRelay relay)
    {
        _tracker = tracker;
        _logger = logger;
        _relay = relay;
    }

    public ApplyOutcome HandleReport(LdapEventEntry entry)
    {
        var outcome = _tracker.HandleReport(entry);
        _logger.Log(outcome);
        _relay.Observed(entry, outcome);
        return outcome;
    }
}
