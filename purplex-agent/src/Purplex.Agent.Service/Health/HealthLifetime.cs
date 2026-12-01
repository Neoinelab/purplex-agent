using Microsoft.Extensions.Hosting;

namespace Purplex.Agent.Service.Health;

/// <summary>
/// 판정 작업과 지표 주소의 시작·멈춤(HEALTH-001 BR-5, BR-50). 보호 경로(수집 전송·내장 필터 포함)가 멈춘 뒤,
/// 상태 파일에 off를 쓰기 전에 멈춘다. 멈출 때는 판정 작업이 완전히 멈춘 뒤 지표 주소를 닫는다. 시작은 오래 걸리지 않고 돌아온다.
/// </summary>
public sealed class HealthLifetime : IHostedService
{
    private readonly HealthRoundScheduler _scheduler;
    private readonly MetricsEndpoint _metrics;

    public HealthLifetime(HealthRoundScheduler scheduler, MetricsEndpoint metrics)
    {
        _scheduler = scheduler;
        _metrics = metrics;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _metrics.Start();
        _scheduler.Start();
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _scheduler.StopAsync().ConfigureAwait(false);
        await _metrics.StopAsync().ConfigureAwait(false);
    }
}
