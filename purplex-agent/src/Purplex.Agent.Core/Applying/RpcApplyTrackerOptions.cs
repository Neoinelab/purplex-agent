using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Logging;

using Purplex.Agent.Core.RpcInjection;

namespace Purplex.Agent.Core.Applying;

public sealed record RpcApplyTrackerOptions
{
    public required StatusReasons Reasons { get; init; }

    public required IAgentLog Log { get; init; }

    /// <summary>새 문서를 쓸 때 그 해시를 최근 문서로 기억시킬 곳. 없으면 해시 확인에 알리지 않는다.</summary>
    public RulesetHashWatch? HashWatch { get; init; }

    /// <summary>있으면 적용·불일치·거부·큰 일련번호 로그를 종류별로 60초에 한 번만 남긴다(BR-66). 없으면 <see cref="Log"/>에 그대로 남긴다.</summary>
    public RpcLogGate? Gate { get; init; }

    /// <summary>쓰기에 성공한 문서의 규칙 수·버전을 적어 둘 장부. 없으면 적지 않는다(HEALTH-001 BR-19).</summary>
    public PublishedRuleLedger? Ledger { get; init; }

    /// <summary>장부에 적을 쓴 시각을 재는 시계. <see cref="Ledger"/>와 함께 있어야 장부에 적는다.</summary>
    public TimeProvider? Clock { get; init; }

    /// <summary>protection_removed의 이유를 적어 둘 시도 기록. 없으면 적지 않는다(PORTAL-004 BR-52).</summary>
    public RpcAttemptLedger? Attempts { get; init; }

    /// <summary>있으면 현재 문서와 맞지 않아 무시한 적용 보고를 진단으로 남긴다.</summary>
    public IDiagnosticTrace? Trace { get; init; }
}
