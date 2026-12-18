namespace Purplex.Agent.Core.Events;

/// <summary>
/// 채널마다 따로 세는 처리 수·차단 수를 한 값으로 합친다. 켜지지 않은 보호의 카운터는 null로 넘기며 0으로 센다(HEALTH-001 BR-18).
/// 상태 정보와 포털 총계가 같은 합을 쓰게 하려고 한 곳에 둔다.
/// </summary>
public sealed class CombinedRuntimeCounters
{
    private readonly RuntimeCounters? _ldap;
    private readonly RuntimeCounters? _rpc;

    public CombinedRuntimeCounters(RuntimeCounters? ldap, RuntimeCounters? rpc)
    {
        _ldap = ldap;
        _rpc = rpc;
    }

    public long Processed => (_ldap?.Processed ?? 0) + (_rpc?.Processed ?? 0);

    public long Blocked => (_ldap?.Blocked ?? 0) + (_rpc?.Blocked ?? 0);

    public long DllLost => (_ldap?.DllLosses.Total ?? 0) + (_rpc?.DllLosses.Total ?? 0);

    public long Allowed => Processed - Blocked;

    /// <summary>두 채널의 마지막 처리 시각 중 더 늦은 것. 둘 다 없으면 null.</summary>
    public DateTimeOffset? LastProcessedAt => Later(_ldap?.LastProcessedAt, _rpc?.LastProcessedAt);

    private static DateTimeOffset? Later(DateTimeOffset? first, DateTimeOffset? second) =>
        (first, second) switch
        {
            ({ } a, { } b) => a > b ? a : b,
            ({ } a, null) => a,
            _ => second,
        };
}
