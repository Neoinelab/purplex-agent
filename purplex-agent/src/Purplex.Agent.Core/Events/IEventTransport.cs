namespace Purplex.Agent.Core.Events;

/// <summary>Collector로 보내는 전송 창구. 성공하면 true.</summary>
public interface IEventTransport
{
    Task<bool> SendAsync(NormalizedEvent item, CancellationToken cancellationToken);
}
