using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Rules;

public interface IRuleApplier
{
    RulePublishOutcome Apply(RuleFileContent file, ApplyOrigin origin);
}
