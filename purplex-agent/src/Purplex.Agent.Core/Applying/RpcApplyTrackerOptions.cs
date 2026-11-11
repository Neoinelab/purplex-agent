using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Applying;

public sealed record RpcApplyTrackerOptions
{
    public required StatusReasons Reasons { get; init; }

    public required IAgentLog Log { get; init; }

    /// <summary>새 문서를 쓸 때 그 해시를 최근 문서로 기억시킬 곳. 없으면 해시 확인에 알리지 않는다.</summary>
    public RulesetHashWatch? HashWatch { get; init; }

    /// <summary>있으면 적용·불일치·거부·큰 일련번호 로그를 종류별로 60초에 한 번만 남긴다(BR-66). 없으면 <see cref="Log"/>에 그대로 남긴다.</summary>
    public RpcLogGate? Gate { get; init; }
}
