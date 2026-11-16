using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Service.Logging;

/// <summary>종료 경고의 파일 쓰기가 제한된 종료 대기를 막지 않게 하고, 로그 소유자가 닫히기 전에 전달을 마친다.</summary>
public sealed class ShutdownWarnings : IDisposable, IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly IAgentLog _log;
    private readonly List<Task> _deliveries = [];
    private Task? _draining;
    private Exception? _failure;

    public ShutdownWarnings(IAgentLog log) => _log = log;

    public Exception? Failure => Volatile.Read(ref _failure);

    public Task RequestWarning(string message)
    {
        lock (_gate)
        {
            var delivery = _draining is null
                ? Task.Run(() => _log.Warning(message), CancellationToken.None)
                : Task.FromException(new ObjectDisposedException(nameof(ShutdownWarnings)));
            _deliveries.Add(delivery);
            ObserveFailure(delivery);
            return delivery;
        }
    }

    public void Dispose()
    {
        Drain().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return new ValueTask(Drain());
    }

    private Task Drain()
    {
        lock (_gate)
        {
            return _draining ??= Task.WhenAll(_deliveries);
        }
    }

    private void ObserveFailure(Task delivery)
    {
        _ = delivery.ContinueWith(
            completed => Interlocked.Exchange(ref _failure, completed.Exception),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}
