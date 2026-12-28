namespace Purplex.Agent.Core.Events;

/// <summary>
/// 이벤트 수만 세고 보냄을 돌려주는 전송 창구(LDAP-001 BR-66). 네트워크를 쓰지 않는다. 서비스 모드가 아닐 때 이 자리에 쓴다.
/// </summary>
public sealed class CountingEventTransport : IEventTransport
{
    private long _sent;

    public long SentCount => Interlocked.Read(ref _sent);

    public Task<SendResult> SendStoredAsync(NormalizedEvent item, CancellationToken cancellationToken) => SendAsync(item, cancellationToken);

    public Task<SendResult> SendAsync(NormalizedEvent item, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _sent);
        return Task.FromResult(SendResult.Sent);
    }
}
