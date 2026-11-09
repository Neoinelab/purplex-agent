using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>
/// 파이프 서버를 배경에서 돌리고 첫 만들기 결과를 알린다(BR-27의 3단계, BR-30).
/// 서버는 첫 만들기를 첫 대기 지점 앞에서 끝내므로, 돌리기를 시작한 직후의 상태가 첫 만들기의 결과다.
/// 성공은 연결을 기다리거나 연결된 상태뿐이다. 재시도 대기와, 예상 못 한 예외로 멈춘 상태는 실패다.
/// 한 번 멈추면 다시 시작하지 않는다(BR-59).
/// </summary>
public sealed class PipeServerStarter : IPipeStarter, IDisposable
{
    private readonly EventPipeServer _server;
    private readonly object _gate = new();
    private CancellationTokenSource? _stop;
    private Task? _running;
    private bool _stopped;

    public PipeServerStarter(EventPipeServer server)
    {
        _server = server;
    }

    public Task<bool> StartAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_stopped)
            {
                return Task.FromResult(false);
            }

            if (_running is null)
            {
                _stop = new CancellationTokenSource();
                _running = _server.RunAsync(_stop.Token);
            }

            return Task.FromResult(_server.State is PipeServerState.WaitingForConnection or PipeServerState.Connected);
        }
    }

    public async Task StopAsync()
    {
        Task? running;
        lock (_gate)
        {
            _stopped = true;
            running = _running;
            _running = null;
        }

        if (running is null)
        {
            return;
        }

        await _stop!.CancelAsync().ConfigureAwait(false);
        try
        {
            await running.ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // 서버가 예상 못 한 예외로 이미 멈춘 경우다. 멈추는 중이므로 그 실패를 다시 던지지 않는다.
        }
    }

    public void Dispose() => _stop?.Dispose();
}
