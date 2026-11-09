namespace Purplex.Agent.Core.Events;

/// <summary>
/// 이벤트 수만 세고 성공을 돌려주는 전송 창구(BR-66). 네트워크를 쓰지 않는다. 실제 전송은 Phase 6이 이 자리에 끼운다.
/// </summary>
public sealed class CountingEventTransport : IEventTransport
{
    private long _sent;

    public long SentCount => Interlocked.Read(ref _sent);

    public Task<bool> SendAsync(NormalizedEvent item, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _sent);
        return Task.FromResult(true);
    }
}
