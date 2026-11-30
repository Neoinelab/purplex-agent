using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Service.Portal.Logs;

/// <summary>log_file_list를 처리한다(PORTAL-003 BR-31~BR-34).</summary>
public sealed class LogFileListMessageHandler : IPortalHandler
{
    public const string MessageType = "log_file_list";

    private readonly PortalReplies _replies;
    private readonly LogFileListHandler _handler;

    public LogFileListMessageHandler(PortalReplies replies, LogFileListHandler handler)
    {
        _replies = replies;
        _handler = handler;
    }

    public async Task<string?> HandleAsync(string content, CancellationToken cancellationToken)
    {
        var session = _replies.Current;
        var reply = _handler.Handle();
        _replies.WriteAll(reply.Logs);
        if (session is not null)
        {
            await _replies.SendAsync(session, new PortalReply(MessageType, reply.Payloads[0]), cancellationToken).ConfigureAwait(false);
        }

        return null;
    }
}
