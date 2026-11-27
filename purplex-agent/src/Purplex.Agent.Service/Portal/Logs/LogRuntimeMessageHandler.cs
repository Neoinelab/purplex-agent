using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Service.Portal.Logs;

/// <summary>log_runtime을 처리한다. 최근 줄로 응답한 뒤 실시간 전송을 시작하고, 돌던 전송은 멈춘다(PORTAL-003 BR-23·BR-29).</summary>
public sealed class LogRuntimeMessageHandler : IPortalHandler
{
    public const string MessageType = "log_runtime";

    private readonly PortalReplies _replies;
    private readonly LogRuntimeHandler _handler;
    private readonly LiveLogSender _live;

    public LogRuntimeMessageHandler(PortalReplies replies, LogRuntimeHandler handler, LiveLogSender live)
    {
        _replies = replies;
        _handler = handler;
        _live = live;
    }

    public async Task<string?> HandleAsync(string content, CancellationToken cancellationToken)
    {
        var session = _replies.Current;
        var reply = _handler.Handle(content);
        _replies.WriteAll(reply.Reply.Logs.Where(entry => entry.Severity != PortalLogSeverity.Information));
        if (session is null)
        {
            return null;
        }

        var sent = await _replies.SendAsync(session, new PortalReply(MessageType, reply.Reply.Payloads[0]), cancellationToken).ConfigureAwait(false);
        if (sent && reply.Live is { } tail)
        {
            StartLive(new LiveStart { Session = session, Tail = tail, ServiceStop = cancellationToken }, reply.Reply);
        }

        return null;
    }

    private void StartLive(LiveStart start, PortalLogReply reply)
    {
        _live.Replace(start, "새 log_runtime 요청");
        _replies.WriteAll(reply.Logs.Where(entry => entry.Severity == PortalLogSeverity.Information));
    }
}
