using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;

namespace Purplex.Agent.Service.Health;

/// <summary>
/// 상태 정보 만들기는 처리 수 원천을 하나만 받는다. 채널마다 따로 세는 RPC 처리 수·차단 수와 마지막 처리 시각을 여기서 더해
/// <c>totalProcessed</c>·<c>blockedCount</c>·<c>allowedCount</c>가 LDAP+RPC 합이 되게 한다(HEALTH-001 BR-18).
/// </summary>
public sealed class RpcCountersComposer : IAgentHealthComposer
{
    private readonly IAgentHealthComposer _inner;
    private readonly RuntimeCounters _rpc;

    public RpcCountersComposer(IAgentHealthComposer inner, RuntimeCounters rpc)
    {
        _inner = inner;
        _rpc = rpc;
    }

    public AgentHealth Compose(DateTimeOffset timestamp, IReadOnlyList<string> reasons)
    {
        var health = _inner.Compose(timestamp, reasons);
        var processed = _rpc.Processed;
        var blocked = _rpc.Blocked;
        return health with
        {
            TotalProcessed = health.TotalProcessed + processed,
            BlockedCount = health.BlockedCount + blocked,
            AllowedCount = health.AllowedCount + processed - blocked,
            LastEventAt = Later(health.LastEventAt, _rpc.LastProcessedAt),
        };
    }

    private static DateTimeOffset? Later(DateTimeOffset? first, DateTimeOffset? second) =>
        (first, second) switch
        {
            ({ } a, { } b) => a > b ? a : b,
            ({ } a, null) => a,
            _ => second,
        };
}
