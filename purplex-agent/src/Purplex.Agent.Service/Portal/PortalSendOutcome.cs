namespace Purplex.Agent.Service.Portal;

public enum PortalSendStatus
{
    Sent,
    TimedOut,
    Cancelled,
    Failed,
}

/// <summary>메시지 하나를 보낸 결과. 실패하면 예외를 함께 둔다.</summary>
public sealed record PortalSendOutcome(PortalSendStatus Status, Exception? Failure = null);
