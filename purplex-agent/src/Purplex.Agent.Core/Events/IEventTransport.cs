namespace Purplex.Agent.Core.Events;

/// <summary>Collector로 보내는 전송 창구. Collector 쪽 오류는 예외가 아니라 결과로 돌려준다(COLL-001 BR-65).</summary>
public interface IEventTransport
{
    Task<SendResult> SendAsync(NormalizedEvent item, CancellationToken cancellationToken);

    /// <summary>
    /// WAL에 쌓인 이벤트를 보낸다. <see cref="SendAsync"/>와 동시에 부를 수 있다(PIPE-001 BR-25).
    /// </summary>
    Task<SendResult> SendStoredAsync(NormalizedEvent item, CancellationToken cancellationToken);
}
