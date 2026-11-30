using System.Collections.Concurrent;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Portal;

public enum PortalDispatchKind
{
    Acknowledged,
    Health,
    Handled,
    NotYetHandled,
    Unknown,
}

/// <summary>나누기 결과. 로그 한 줄과 응답 내용(없으면 null)을 호출한 쪽이 처리한다.</summary>
public sealed record PortalDispatch(PortalDispatchKind Kind, string? LogLine, string? ResponsePayload);

/// <summary>PORTAL-002·003이 자기 messageType의 처리를 붙이는 포트.</summary>
public interface IPortalHandler
{
    Task<string?> HandleAsync(string content, CancellationToken cancellationToken);
}

/// <summary>받은 메시지를 종류에 따라 나눈다(BR-34~BR-36). 자리마다 처리는 하나뿐이고 PORTAL-001이 맡는 자리에는 붙일 수 없다(BR-35).</summary>
public sealed class PortalDispatchTable
{
    private readonly ConcurrentDictionary<string, IPortalHandler> _handlers = new(StringComparer.Ordinal);

    public void Attach(string messageType, IPortalHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        if (!PortalMessageTypes.IsAttachable(messageType) || !_handlers.TryAdd(messageType, handler))
        {
            throw new InvalidOperationException($"처리를 붙일 수 없는 자리입니다: {RpcInputText.Tidy(messageType)}");
        }
    }

    public async Task<PortalDispatch> DispatchAsync(PortalMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var type = message.MessageType;
        switch (type)
        {
            case PortalMessageTypes.Register or PortalMessageTypes.Unregister or PortalMessageTypes.Heartbeat:
                return new PortalDispatch(PortalDispatchKind.Acknowledged, PortalLogText.ResponseReceived(type), null);
            case PortalMessageTypes.Health:
                return new PortalDispatch(PortalDispatchKind.Health, null, null);
        }

        if (_handlers.TryGetValue(type, out var handler))
        {
            var payload = await handler.HandleAsync(message.Content, cancellationToken).ConfigureAwait(false);
            return new PortalDispatch(PortalDispatchKind.Handled, null, payload);
        }

        return PortalMessageTypes.IsAttachable(type)
            ? new PortalDispatch(PortalDispatchKind.NotYetHandled, PortalLogText.NotYetHandled(type), null)
            : new PortalDispatch(PortalDispatchKind.Unknown, PortalLogText.UnknownMessage(type), null);
    }
}
