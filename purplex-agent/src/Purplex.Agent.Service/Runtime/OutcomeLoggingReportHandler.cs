using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Service.Runtime;

/// <summary>적용 보고를 처리한 결과에 되돌리지 못한 일이 있으면 경고로 남긴다(LDAP-002 BR-69).</summary>
public sealed class OutcomeLoggingReportHandler : IApplyReportHandler
{
    private readonly ApplyTracker _tracker;
    private readonly ApplyOutcomeLogger _logger;

    public OutcomeLoggingReportHandler(ApplyTracker tracker, ApplyOutcomeLogger logger)
    {
        _tracker = tracker;
        _logger = logger;
    }

    public ApplyOutcome HandleReport(LdapEventEntry entry)
    {
        var outcome = _tracker.HandleReport(entry);
        _logger.Log(outcome);
        return outcome;
    }
}
