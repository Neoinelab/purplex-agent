using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Service.Portal.Logs;

/// <summary>log_level_change를 처리한다. 판단은 Core <see cref="LogLevelHandler"/>가 하고, 여기서는 L301을 먼저 남기고 응답을 보낸다(PORTAL-003 BR-12·BR-15).</summary>
public sealed class LogLevelMessageHandler : IPortalHandler
{
    public const string MessageType = "log_level_change";

    private readonly PortalReplies _replies;
    private readonly LogLevelHandler _handler;
    private readonly LevelChangeLogControl _control;

    public LogLevelMessageHandler(PortalReplies replies, LogLevelHandler handler, LevelChangeLogControl control)
    {
        _replies = replies;
        _handler = handler;
        _control = control;
    }

    public async Task<string?> HandleAsync(string content, CancellationToken cancellationToken)
    {
        var session = _replies.Current;
        var reply = _handler.Handle(content);
        var already = _control.TakeLogged();
        _replies.WriteAll(reply.Logs.Where(entry => entry.Text != already));
        if (session is not null)
        {
            await _replies.SendAsync(session, new PortalReply(MessageType, reply.Payloads[0]), cancellationToken).ConfigureAwait(false);
        }

        return null;
    }
}
