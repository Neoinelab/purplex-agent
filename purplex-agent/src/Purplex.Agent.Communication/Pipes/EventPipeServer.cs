using Purplex.Agent.Communication.Channels;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>
/// 파이프 인스턴스 하나를 만들어 연결을 기다리고 줄을 읽는다. 연결이 끊기면 새 인스턴스로 다시 기다리고,
/// 만들기가 실패하면 10초 간격으로 횟수 제한 없이 다시 시도한다(BR-47). 취소하면 예외 없이 끝난다.
/// </summary>
public sealed class EventPipeServer
{
    private const int ReadBufferBytes = 65536;
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(10);

    private readonly IEventPipePort _port;
    private readonly IPipeServerObserver _observer;
    private readonly TimeProvider _clock;
    private readonly PipeLineSplitter _splitter = new();
    private int _state = (int)PipeServerState.Starting;
    private int _createAttempts;

    public EventPipeServer(IEventPipePort port, IPipeServerObserver observer, TimeProvider clock)
    {
        _port = port;
        _observer = observer;
        _clock = clock;
    }

    public PipeServerState State => (PipeServerState)Volatile.Read(ref _state);

    public int CreateAttempts => Volatile.Read(ref _createAttempts);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var started = _clock.GetUtcNow();
                if (!await ServeOneAsync(cancellationToken).ConfigureAwait(false))
                {
                    SetState(PipeServerState.RetryWaiting);
                    // 시계가 뒤로 가도 대기가 10초를 넘지 않게 지난 시간은 0 이상으로 본다.
                    var elapsed = _clock.GetUtcNow() - started;
                    var remaining = RetryInterval - (elapsed > TimeSpan.Zero ? elapsed : TimeSpan.Zero);
                    if (remaining > TimeSpan.Zero)
                    {
                        await Task.Delay(remaining, _clock, cancellationToken).ConfigureAwait(false);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 취소는 정상 종료다.
        }
        finally
        {
            SetState(PipeServerState.Stopped);
        }
    }

    /// <summary>한 번의 만들기-연결-읽기. 만들거나 기다리다 실패하면 false라서 호출자가 간격을 둔다.</summary>
    private async Task<bool> ServeOneAsync(CancellationToken cancellationToken)
    {
        IEventPipeListener listener;
        Interlocked.Increment(ref _createAttempts);
        try
        {
            listener = _port.Create();
        }
        catch (Exception exception) when (exception is IOException or ChannelOpenException or UnauthorizedAccessException)
        {
            // 먼저 있던 파이프가 접근을 막는 경우도 멈추지 않고 재시도한다(BR-47).
            return false;
        }

        using (listener)
        {
            SetState(PipeServerState.WaitingForConnection);
            try
            {
                await listener.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return false;
            }

            await ReadUntilClosedAsync(listener, cancellationToken).ConfigureAwait(false);
            return true;
        }
    }

    private async Task ReadUntilClosedAsync(IEventPipeListener listener, CancellationToken cancellationToken)
    {
        SetState(PipeServerState.Connected);
        _observer.ConnectionChanged(true);
        var buffer = new byte[ReadBufferBytes];
        try
        {
            while (true)
            {
                var read = await listener.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    return;
                }

                foreach (var line in _splitter.Feed(buffer.AsSpan(0, read)))
                {
                    _observer.LineReceived(line);
                }
            }
        }
        catch (IOException)
        {
            // 상대가 비정상으로 끊은 경우도 끊김과 같게 다룬다.
        }
        finally
        {
            _splitter.Disconnected();
            _observer.ConnectionChanged(false);
            TryDisconnect(listener);
        }
    }

    private static void TryDisconnect(IEventPipeListener listener)
    {
        try
        {
            listener.Disconnect();
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or ObjectDisposedException)
        {
            // 이미 끊긴 인스턴스다. 곧 Dispose로 닫는다.
        }
    }

    private void SetState(PipeServerState state) => Volatile.Write(ref _state, (int)state);
}
