using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.LogRetention;

namespace Purplex.Agent.Service.LogCleanup;

/// <summary>
/// 로그 정리 작업(LOG-001 BR-28·BR-29). 시작 60초 뒤 첫 회차, 이후 앞 회차가 끝난 때부터 3,600초마다 돈다.
/// 한 회차가 주기보다 길어도 회차가 겹치지 않고, 멈출 때는 진행 중인 회차를 최대 5,000ms만 기다린다.
/// </summary>
public sealed class LogCleanupWork : IHostedService, IDisposable
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(3600);
    private static readonly TimeSpan StopWait = TimeSpan.FromMilliseconds(5000);

    private readonly LogRetentionRound _round;
    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;
    private CancellationTokenSource? _stop;
    private Task _loop = Task.CompletedTask;
    private bool _running;

    public LogCleanupWork(LogRetentionRound round, TimeProvider clock, IAgentLog log)
    {
        _round = round;
        _clock = clock;
        _log = log;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _stop = new CancellationTokenSource();
        var token = _stop.Token;
        // 첫 대기 타이머를 시작 안에서 걸어 시작 시각 기준 60초가 되게 한다.
        var first = Task.Delay(FirstDelay, _clock, token);
        _loop = Task.Run(() => RunAsync(first, token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_stop is null)
        {
            return;
        }

        // 회차가 돌지 않고 쉬는 중이면 기다릴 것이 없다. 5,000ms 타이머를 만들지 않아 다른 멈춤 단계의 대기와 섞이지 않게 한다.
        _stop.Cancel();
        if (_loop.IsCompleted || !Volatile.Read(ref _running))
        {
            return;
        }

        try
        {
            await _loop.WaitAsync(StopWait, _clock, CancellationToken.None).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // 회차가 멈춤 요청에 답하지 않아도 서비스 멈춤을 더 늦추지 않는다.
        }
    }

    public void Dispose() => _stop?.Dispose();

    private async Task RunAsync(Task firstWait, CancellationToken stop)
    {
        try
        {
            await firstWait.ConfigureAwait(false);
            while (true)
            {
                RunOnce(stop);
                await Task.Delay(Interval, _clock, stop).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // 멈추라는 요청이다. 정상 종료다.
        }
    }

    private void RunOnce(CancellationToken stop)
    {
        Volatile.Write(ref _running, true);
        try
        {
            var today = DateOnly.FromDateTime(_clock.GetLocalNow().DateTime);
            _round.Run(today, stop);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            // 워커 루프 경계다. 예외 메시지는 경로를 담을 수 있어 형식 이름만 남기고 서비스는 계속 돈다(BR-34, BR-37).
            _log.Error(RetentionLogText.RoundFailed(exception.GetType().Name));
        }
        finally
        {
            Volatile.Write(ref _running, false);
        }
    }
}
