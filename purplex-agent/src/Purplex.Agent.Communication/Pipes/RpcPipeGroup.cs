using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>
/// RPC 파이프 서버 묶음을 배경에서 돌리고 멈춘다(RPC-004 BR-10 6번, BR-22). 서버마다 첫 만들기를 재시도하므로 돌리기 시작만 하고 돌아온다.
/// 멈춘 뒤에는 다시 열지 않아 멈추는 서비스가 파이프를 새로 만들지 않는다(BR-24).
/// </summary>
public sealed class RpcPipeGroup : IRpcPipeStarter, IDisposable
{
    private readonly RpcPipeServers _servers;
    private readonly object _gate = new();
    private CancellationTokenSource? _cancel;
    private Task? _running;
    private bool _closed;

    public RpcPipeGroup(RpcPipeServers servers)
    {
        _servers = servers;
    }

    public Task OpenServersAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (!_closed && _running is null)
            {
                _cancel = new CancellationTokenSource();
                _running = _servers.RunAsync(_cancel.Token);
            }
        }

        return Task.CompletedTask;
    }

    public async Task CloseServersAsync()
    {
        Task? running;
        lock (_gate)
        {
            _closed = true;
            running = _running;
            _running = null;
        }

        if (running is null)
        {
            return;
        }

        await _cancel!.CancelAsync().ConfigureAwait(false);
        try
        {
            await running.ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // 서버가 예상 못 한 예외로 이미 멈춘 경우다. 멈추는 중이므로 그 실패를 다시 던지지 않는다.
        }
    }

    public void Dispose() => _cancel?.Dispose();
}
