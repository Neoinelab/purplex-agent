using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Applying;

public sealed record ApplyTrackerOptions
{
    public Purplex.Agent.Core.Hook.UserSidUpdates? UserSids { get; init; }
    public required StatusReasons Reasons { get; init; }

    public required TimeProvider Clock { get; init; }

    /// <summary>한 번 쓰고 보고를 기다리는 시간. 지나면 같은 문서를 다시 쓴다(PORTAL-004 BR-1).</summary>
    public TimeSpan ReportTimeout { get; init; } = TimeSpan.FromSeconds(10);

    public RuleFileBaseline Baseline { get; init; } = new();

    /// <summary>쓰기에 성공한 문서의 규칙 수·버전을 적어 둘 장부. 없으면 적지 않는다(HEALTH-001 BR-19).</summary>
    public PublishedRuleLedger? Ledger { get; init; }

    /// <summary>되돌린 뒤의 미적용 기록 저장소. 없으면 메모리에만 둔다.</summary>
    public INotAppliedStore? NotApplied { get; init; }

    /// <summary>미적용 기록에 적을 LSASS PID를 읽는 곳. 없으면 PID는 null이다.</summary>
    public LsassInjectionJournal? Journal { get; init; }

    /// <summary>적용이 확인되면 그 문서에 없는 그룹의 기억을 버린다(AGT-002 BR-4). 없으면 아무것도 하지 않는다.</summary>
    public GroupSidMemory? GroupSids { get; init; }
}
