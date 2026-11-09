using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Applying;

public sealed record ApplyTrackerOptions
{
    public required StatusReasons Reasons { get; init; }

    public required TimeProvider Clock { get; init; }

    public TimeSpan ReportTimeout { get; init; } = TimeSpan.FromSeconds(10);

    public RuleFileBaseline Baseline { get; init; } = new();
}
