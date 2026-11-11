using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>
/// 연결되면 연결 PID를 물어 줄 라우터에 알린다. 묻기에 실패하면 경고를 남기고 읽기를 곧바로 끝내
/// 서버가 연결을 끊고 바로 다음 인스턴스를 만들게 한다(RPC-001 BR-30). 10초 재시도 대기는 만들기 실패에만 쓰기 때문이다.
/// </summary>
internal sealed class PidCheckedListener : IEventPipeListener
{
    private readonly IRpcPipeListener _inner;
    private readonly RpcLineRouter _router;
    private readonly IAgentLog _log;
    private bool _rejected;

    public PidCheckedListener(IRpcPipeListener inner, RpcLineRouter router, IAgentLog log)
    {
        _inner = inner;
        _router = router;
        _log = log;
    }

    public async Task WaitForConnectionAsync(CancellationToken cancellationToken)
    {
        await _inner.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
        if (_inner.TryGetClientProcessId(out var processId, out var errorCode))
        {
            _router.Attach(processId);
            return;
        }

        _rejected = true;
        _log.Warning($"RPC 이벤트 연결의 프로세스 번호를 얻지 못해 연결을 끊었습니다 (오류 {errorCode})");
    }

    public Task<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        _rejected ? Task.FromResult(0) : _inner.ReadAsync(buffer, cancellationToken);

    public void Disconnect() => _inner.Disconnect();

    public void Dispose() => _inner.Dispose();
}
