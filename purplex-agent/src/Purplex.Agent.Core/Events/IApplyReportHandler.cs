using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Events;

/// <summary>DLL이 보낸 적용 보고(config_updated, config_rejected)를 받는 입구.</summary>
public interface IApplyReportHandler
{
    ApplyOutcome HandleReport(LdapEventEntry entry);
}
