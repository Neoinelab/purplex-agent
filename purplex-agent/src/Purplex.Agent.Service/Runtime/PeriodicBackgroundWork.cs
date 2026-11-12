using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Runtime;

/// <summary>
/// 주기 처리(100밀리초)를 돌리고 멈춘다(BR-62). 멈출 때는 버퍼에 남은 것을 한 번 더 처리해
/// 이벤트와 최근 이벤트 파일의 마지막 줄이 사라지지 않게 한다. consumer는 두 보호가 함께 쓰므로 여기서 다루지 않는다(RPC-004 BR-15).
/// </summary>
public sealed class PeriodicBackgroundWork : IBackgroundWork, IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    private readonly PeriodicWork _work;
    private readonly TimeProvider _clock;
    private CancellationTokenSource? _stop;
    private Task? _loop;

    public PeriodicBackgroundWork(PeriodicWork work, TimeProvider clock)
    {
        _work = work;
        _clock = clock;
    }

    public void Start()
    {
        _stop = new CancellationTokenSource();
        var token = _stop.Token;
        _loop = Task.Run(() => LoopAsync(token), CancellationToken.None);
    }

    public async Task StopAsync()
    {
        if (_stop is null || _loop is null)
        {
            return;
        }

        await _stop.CancelAsync().ConfigureAwait(false);
        await _loop.ConfigureAwait(false);
        _work.RunOnce();
        _stop.Dispose();
        _stop = null;
    }

    public void Dispose() => _stop?.Dispose();

    private async Task LoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(Interval, _clock);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                _work.RunOnce();
            }
        }
        catch (OperationCanceledException)
        {
            // 멈추라는 요청이다. 정상 종료다.
        }
    }
}
