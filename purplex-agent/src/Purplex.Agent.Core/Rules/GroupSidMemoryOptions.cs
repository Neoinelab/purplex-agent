using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Rules;

public sealed record GroupSidMemoryOptions
{
    public required StatusReasons Reasons { get; init; }

    public required IAgentLog Log { get; init; }

    public required TimeProvider Clock { get; init; }
}
