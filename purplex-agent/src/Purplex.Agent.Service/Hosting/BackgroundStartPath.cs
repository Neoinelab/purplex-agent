using Purplex.Agent.Core.Logging;
using Purplex.Agent.Service.Logging;

namespace Purplex.Agent.Service.Hosting;

/// <summary>
/// 시작 경로 하나를 배경 작업으로 띄우고(LDAP-002 BR-57), 취소 완료와 종료 대기를 함께 10초로 제한한다(BR-59, RPC-004 BR-22).
/// 제한 뒤에도 진행 중인 호출은 자기 자원을 정리한다. 로그 소유자의 최종 전달 대기는 이 경로의 반환 상한과 구분한다.
/// </summary>
public sealed class BackgroundStartPath : IDisposable
{
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(10);

    private readonly object _gate = new();
    private readonly TimeProvider _clock;
    private readonly ShutdownWarnings _warnings;
    private readonly bool _ownsWarnings;
    private readonly CancellationTokenSource _stop = new();
    private Task? _running;
    private Task? _cancelling;
    private Task? _stopping;
    private Task? _settled;
    private Task? _cleanup;
    private Task _warningDelivery = Task.CompletedTask;
    private Exception? _failure;
    private bool _disposeRequested;

    public BackgroundStartPath(TimeProvider clock, IAgentLog log, ShutdownWarnings? warnings = null)
    {
        _clock = clock;
        _warnings = warnings ?? new ShutdownWarnings(log);
        _ownsWarnings = warnings is null;
    }

    public Task WarningDelivery => Volatile.Read(ref _warningDelivery);

    public Exception? Failure => Volatile.Read(ref _failure);

    /// <summary>중지를 요청한 뒤에는 시작하지 않는다. 멈춘 서비스가 파이프 서버를 새로 만들지 않게 한다.</summary>
    public void Launch(Func<CancellationToken, Task> run)
    {
        lock (_gate)
        {
            if (!_disposeRequested && _cancelling is null && _running is null)
            {
                var token = _stop.Token;
                _running = Task.Run(() => run(token), CancellationToken.None);
                ObserveFailure(_running);
            }
        }
    }

    public Task CancelAndWaitAsync(string timeoutWarning, CancellationToken cancellationToken, Task? additionalStop = null)
    {
        lock (_gate)
        {
            if (_stopping is not null || _disposeRequested)
            {
                return _stopping ?? Task.CompletedTask;
            }

            _settled = Task.WhenAll(CancelOnce(), _running ?? Task.CompletedTask, additionalStop ?? Task.CompletedTask);
            ObserveFailure(_settled);
            _stopping = WaitForStopAsync(_settled, timeoutWarning, cancellationToken);
            ObserveFailure(_stopping);
            return _stopping;
        }
    }

    private async Task WaitForStopAsync(Task stopped, string timeoutWarning, CancellationToken cancellationToken)
    {
        try
        {
            await stopped.WaitAsync(StopWait, _clock, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            Volatile.Write(ref _warningDelivery, _warnings.RequestWarning(timeoutWarning));
        }
    }

    public Task RequestCancellationAsync()
    {
        lock (_gate)
        {
            return CancelOnce();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposeRequested)
            {
                return;
            }

            _disposeRequested = true;
            var completion = Task.WhenAll(CancelOnce(), _running ?? Task.CompletedTask, _settled ?? Task.CompletedTask);
            ObserveFailure(completion);
            _cleanup = Task.Run(() => CleanupAsync(completion), CancellationToken.None);
            ObserveFailure(_cleanup);
        }

        GC.SuppressFinalize(this);
    }

    private Task CancelOnce()
    {
        if (_cancelling is null)
        {
            _cancelling = _stop.CancelAsync();
            ObserveFailure(_cancelling);
        }

        return _cancelling;
    }

    private async Task CleanupAsync(Task completion)
    {
        try
        {
            await completion.ConfigureAwait(false);
        }
        finally
        {
            _stop.Dispose();
            if (_ownsWarnings)
            {
                await _warnings.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private void ObserveFailure(Task task)
    {
        _ = task.ContinueWith(
            completed => Interlocked.Exchange(ref _failure, completed.Exception),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}
