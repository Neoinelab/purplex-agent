using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.RpcInjection;

namespace Purplex.Agent.Injection.Processes;

/// <summary>알림을 받는 동안 구독 장애를 복구한다. 실제 주입은 후보를 받는 작업이 맡는다.</summary>
public sealed class WindowsProcessCreationSource : IProcessCreationSource, IDisposable
{
    private readonly object _gate = new();
    private readonly IProcessWatchPort _port;
    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;
    private readonly TaskCompletionSource<bool> _first = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CancellationTokenSource? _stop;
    private Task? _running;
    private bool _closed;
    private DateTimeOffset? _lastReadWarning;

    public WindowsProcessCreationSource(IProcessWatchPort port, TimeProvider clock, IAgentLog log)
    {
        _port = port;
        _clock = clock;
        _log = log;
    }

    public Task<bool> StartAsync(IProcessCandidateSink sink, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_closed)
            {
                return Task.FromResult(false);
            }

            if (_running is null)
            {
                _stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                var token = _stop.Token;
                _running = Task.Run(() => ReceiveAsync(sink, token), CancellationToken.None);
            }

            return _first.Task.WaitAsync(cancellationToken);
        }
    }

    public async Task StopAsync()
    {
        Task? running;
        lock (_gate)
        {
            _closed = true;
            _stop?.Cancel();
            running = _running;
        }

        if (running is not null)
        {
            await running.ConfigureAwait(false);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _closed = true;
            _stop?.Cancel();
        }

        GC.SuppressFinalize(this);
    }

    private async Task ReceiveAsync(IProcessCandidateSink sink, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Run(() => ReceiveSubscription(sink, cancellationToken), CancellationToken.None).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    _first.TrySetResult(false);
                    var stage = exception.Data["WmiReadStage"] as string ?? "구독";
                    _log.Warning($"RPC 새 프로세스 알림을 받지 못했습니다 ({exception.GetType().Name}, 오류 {exception.HResult}, 단계 {stage})");
                }

                await Task.Delay(TimeSpan.FromSeconds(10), _clock, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 서비스 중지 요청이다.
        }
        finally
        {
            _first.TrySetCanceled(cancellationToken.IsCancellationRequested ? cancellationToken : new CancellationToken(true));
            lock (_gate)
            {
                _stop?.Dispose();
                _stop = null;
            }
        }
    }

    private void ReceiveSubscription(IProcessCandidateSink sink, CancellationToken cancellationToken)
    {
        using var subscription = _port.Open();
        _first.TrySetResult(true);
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var entry = subscription.Receive(cancellationToken);
                if (entry is { ProcessId: > 0 } && !cancellationToken.IsCancellationRequested)
                {
                    sink.Offer(entry);
                }
            }
            catch (ProcessNotificationReadException exception)
            {
                WarnUnreadable(exception);
            }
        }
    }

    private void WarnUnreadable(ProcessNotificationReadException exception)
    {
        var now = _clock.GetUtcNow();
        if (_lastReadWarning is null || now - _lastReadWarning >= TimeSpan.FromSeconds(60))
        {
            _lastReadWarning = now;
            _log.Warning($"RPC 새 프로세스 알림의 속성을 읽지 못했습니다 (오류 {exception.HResult}, 단계 {exception.Stage})");
        }
    }
}
