namespace Purplex.Agent.Core.Health;

/// <summary>지표 네 개의 값(BR-48). 마지막 판정의 상태 정보에서 꺼낸다.</summary>
public sealed record HealthMetricFigures(long LdapPending, long RpcPending, double LdapQueueSizeMb, long LdapWriteErrors)
{
    public static HealthMetricFigures Zero { get; } = new(0, 0, 0, 0);
}

/// <summary>마지막 판정이 바꾼 지표 값. 요청이 올 때는 새로 계산하지 않고 이 값만 읽는다(BR-47).</summary>
public sealed class HealthMetricsBoard
{
    private HealthMetricFigures _current = HealthMetricFigures.Zero;

    public HealthMetricFigures Current => Volatile.Read(ref _current);

    public void Update(AgentHealth health)
    {
        ArgumentNullException.ThrowIfNull(health);
        Volatile.Write(ref _current, health.Metrics);
    }
}
