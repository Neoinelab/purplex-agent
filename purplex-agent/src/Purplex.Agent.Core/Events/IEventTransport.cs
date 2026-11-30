namespace Purplex.Agent.Core.Events;

/// <summary>Collector로 보내는 전송 창구. Collector 쪽 오류는 예외가 아니라 결과로 돌려준다(COLL-001 BR-65).</summary>
public interface IEventTransport
{
    Task<SendResult> SendAsync(NormalizedEvent item, CancellationToken cancellationToken);
}
