using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Service.Portal.Logs;

/// <summary>log_runtime_stop을 처리한다. 돌던 전송이 없어도 같은 성공 응답을 보낸다(PORTAL-003 BR-30).</summary>
public sealed class LogRuntimeStopMessageHandler : IPortalHandler
{
    public const string MessageType = "log_runtime_stop";

    private readonly PortalReplies _replies;
    private readonly LiveLogSender _live;

    public LogRuntimeStopMessageHandler(PortalReplies replies, LiveLogSender live)
    {
        _replies = replies;
        _live = live;
    }

    public async Task<string?> HandleAsync(string content, CancellationToken cancellationToken)
    {
        var session = _replies.Current;
        _live.StopCurrent(MessageType);
        if (session is not null)
        {
            await _replies.SendAsync(session, new PortalReply(MessageType, PortalLogPayloads.Stopped()), cancellationToken).ConfigureAwait(false);
        }

        return null;
    }
}
