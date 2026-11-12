using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Runtime;

/// <summary>
/// LDAP·RPC 시작 경로가 함께 쓰는 이벤트 consumer. 메모리 큐는 하나라 consumer도 하나여야 이벤트가 순서대로 한 번씩만 나간다(RPC-004 BR-15).
/// 어느 시작 경로가 먼저 불러도 시작은 한 번이고, 멈추면 다시 시작하지 않는다.
/// </summary>
public sealed class SharedEventConsumer : ISharedConsumer, IDisposable
{
    private readonly EventConsumer _consumer;
    private readonly object _gate = new();
    private CancellationTokenSource? _cancel;
    private Task? _consuming;
    private bool _stopped;

    public SharedEventConsumer(EventConsumer consumer)
    {
        _consumer = consumer;
    }

    public void StartOnce()
    {
        lock (_gate)
        {
            if (_stopped || _consuming is not null)
            {
                return;
            }

            _cancel = new CancellationTokenSource();
            var token = _cancel.Token;
            _consuming = Task.Run(() => _consumer.RunAsync(token), CancellationToken.None);
        }
    }

    public async Task StopAsync()
    {
        Task? consuming;
        lock (_gate)
        {
            _stopped = true;
            consuming = _consuming;
        }

        if (consuming is null)
        {
            return;
        }

        await _cancel!.CancelAsync().ConfigureAwait(false);
        await consuming.ConfigureAwait(false);
    }

    public void Dispose() => _cancel?.Dispose();
}
