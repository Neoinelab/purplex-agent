using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Service.Runtime;

/// <summary>
/// 두 채널 WAL의 배경 작업(PIPE-001 BR-32·BR-44). 시작하면 쓰기 작업 둘을 돌리고 이전 실행의 WAL 확인을 배경에서 시작한다(시작을 기다리게 하지 않음).
/// 멈출 때는 메모리 큐 옮기기가 끝난 뒤 진행 위치를 저장하고 쓰기 작업을 멈춘다. 옮기기는 쓰기 작업이 돌고 있어야 끝날 수 있기 때문이다.
/// </summary>
public sealed class EventWalWork : IDisposable
{
    private readonly EventConsumerSources _sources;
    private readonly WalShutdownSpill _spill;
    private readonly IAgentLog _log;
    private readonly CancellationTokenSource _stop = new();
    private Task[] _writers = [];
    private bool _started;

    public EventWalWork(EventConsumerSources sources, WalShutdownSpill spill, IAgentLog log)
    {
        _sources = sources;
        _spill = spill;
        _log = log;
    }

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        var token = _stop.Token;
        // 쓰기 작업보다 먼저 확인 요청을 동기로 표시해, 이전 WAL 확인이 끝나기 전에 진행 위치를 쓰거나 지우는 틈을 없앤다(BR-78).
        _sources.Ldap.RequestPreviousCheck();
        _sources.Rpc.RequestPreviousCheck();
        _ = OpenPreviousAsync(_sources.Ldap, token);
        _ = OpenPreviousAsync(_sources.Rpc, token);
        _writers =
        [
            Task.Run(() => _sources.Ldap.RunWriterAsync(token), CancellationToken.None),
            Task.Run(() => _sources.Rpc.RunWriterAsync(token), CancellationToken.None),
        ];
    }

    /// <summary>메모리 큐에 남은 이벤트를 WAL로 옮긴다(BR-44 3단계). 쓰기 작업을 시작하지 않은 호스트에서는 옮길 곳이 없어 하지 않는다.</summary>
    public async Task SpillAsync(CancellationToken cancellationToken)
    {
        if (!_started)
        {
            return;
        }

        await _spill.RunAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>진행 위치를 저장하고 쓰기 작업을 멈춘다(BR-44 5단계). 파일은 WAL을 만든 컨테이너가 닫는다.</summary>
    public async Task FinishAsync()
    {
        if (!_started)
        {
            return;
        }

        _sources.Ldap.SavePosition();
        _sources.Rpc.SavePosition();
        await _stop.CancelAsync().ConfigureAwait(false);
        await Task.WhenAll(_writers).ConfigureAwait(false);
    }

    public void Dispose() => _stop.Dispose();

    private async Task OpenPreviousAsync(EventWal wal, CancellationToken cancellationToken)
    {
        try
        {
            await wal.OpenPreviousAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 확인 중에 서비스가 멈췄다. 파일은 그대로 남아 다음 시작이 다시 확인한다.
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // 배경 작업의 경계다. 예상하지 못한 오류로 서비스 전체가 멈추지 않게 남기고 끝낸다.
            _log.Error($"이전 실행의 WAL을 확인하지 못했습니다: {exception.GetType().Name}");
        }
    }
}
