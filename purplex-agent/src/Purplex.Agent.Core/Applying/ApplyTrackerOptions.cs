using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Applying;

public sealed record ApplyTrackerOptions
{
    public required StatusReasons Reasons { get; init; }

    public required TimeProvider Clock { get; init; }

    public TimeSpan ReportTimeout { get; init; } = TimeSpan.FromSeconds(10);

    public RuleFileBaseline Baseline { get; init; } = new();

    /// <summary>쓰기에 성공한 문서의 규칙 수·버전을 적어 둘 장부. 없으면 적지 않는다(HEALTH-001 BR-19).</summary>
    public PublishedRuleLedger? Ledger { get; init; }
}
