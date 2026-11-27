using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>연결 과정의 운영 로그(L1~L4)와 상태 사유를 한 곳에서 남긴다(BR-25).</summary>
public sealed class PortalConnectionNotes
{
    private const string DisconnectedReason = "Collector disconnected: WebSocket";

    private readonly StatusReasons _reasons;
    private readonly PortalLogger _log;
    private readonly PortalOptions _options;

    public PortalConnectionNotes(StatusReasons reasons, PortalLogger log, PortalOptions options)
    {
        _reasons = reasons;
        _log = log;
        _options = options;
    }

    public void Attempting() => _log.Info(PortalLogText.Connecting(_options.Url));

    public void AttemptFailed(string cause, int consecutiveFailures, TimeSpan delay)
    {
        _reasons.Set(StatusReasonSlot.PortalConnection, DisconnectedReason);
        _log.Warn(PortalLogText.ConnectFailed(cause, consecutiveFailures, delay));
    }

    public void HandshakeSucceeded() => _reasons.Clear(StatusReasonSlot.PortalConnection);

    public void Registered(PortalIdentity identity) => _log.Info(PortalLogText.Connected(identity.AgentId, identity.AgentIp));

    public void Disconnected(string cause, TimeSpan delay)
    {
        _reasons.Set(StatusReasonSlot.PortalConnection, DisconnectedReason);
        _log.Warn(PortalLogText.Disconnected(cause, delay));
    }
}
