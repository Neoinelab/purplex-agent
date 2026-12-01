using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Service.Health;

/// <summary>
/// 판정 작업. 시작하자마자 한 번, 그 뒤 <c>HealthCheckIntervalSec</c>마다 판정한다(HEALTH-001 BR-5).
/// 보호 시작 경로를 기다리지 않고, 판정이 주기보다 오래 걸리면 다음 판정은 앞 판정이 끝난 뒤에 해 두 판정이 겹치지 않는다.
/// </summary>
public sealed class HealthRoundScheduler : IDisposable
{
    private readonly HealthCheckRound _round;
    private readonly TimeSpan _interval;
    private readonly TimeProvider _clock;
    private CancellationTokenSource? _stop;
    private Task _loop = Task.CompletedTask;

    public HealthRoundScheduler(HealthCheckRound round, AgentSettings settings, TimeProvider clock)
    {
        _round = round;
        _interval = TimeSpan.FromSeconds(settings.HealthCheckIntervalSec);
        _clock = clock;
    }

    public void Start()
    {
        _stop = new CancellationTokenSource();
        var token = _stop.Token;
        // 타이머를 첫 판정 전에 만들어 첫 판정이 걸린 시간도 주기에 들어가게 한다.
        var timer = new PeriodicTimer(_interval, _clock);
        _loop = Task.Run(() => RunAsync(timer, token), CancellationToken.None);
    }

    public async Task StopAsync()
    {
        if (_stop is null)
        {
            return;
        }

        await _stop.CancelAsync().ConfigureAwait(false);
        await _loop.ConfigureAwait(false);
        _stop.Dispose();
        _stop = null;
    }

    public void Dispose() => _stop?.Dispose();

    private async Task RunAsync(PeriodicTimer timer, CancellationToken cancellationToken)
    {
        using (timer)
        {
            try
            {
                await _round.RunAsync(cancellationToken).ConfigureAwait(false);
                while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
                {
                    await _round.RunAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // 멈추라는 요청이다. 정상 종료다.
            }
        }
    }
}
