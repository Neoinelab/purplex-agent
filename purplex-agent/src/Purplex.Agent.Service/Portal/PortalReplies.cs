using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>포털로 보낼 메시지 하나: 요청과 같은 messageType과 payload 글자.</summary>
public sealed record PortalReply(string MessageType, string Payload);

/// <summary>
/// 포털 요청에 붙은 처리(규칙·로그)가 공통으로 쓰는 응답 보내기와 로그 남기기. 응답은 요청을 받은 세션에만 보내고,
/// 그 세션이 끊겼으면 보내지 않는다. 다시 연결해도 그 응답을 다시 보내지 않는다(PORTAL-001 BR-46, PORTAL-002 BR-28).
/// </summary>
public sealed class PortalReplies
{
    private readonly PortalSessionHolder _holder;
    private readonly PortalLogger _log;

    public PortalReplies(PortalSessionHolder holder, PortalLogger log)
    {
        _holder = holder;
        _log = log;
        _holder.Ended += session => SessionEnded?.Invoke(session);
    }

    /// <summary>열려 있던 세션이 끝났다(끊김 또는 멈춤). 끊김이면 재연결 대기가 이미 시작된 뒤이다.</summary>
    public event Action<PortalSession>? SessionEnded;

    /// <summary>지금 열린 세션. 처리가 요청을 받는 순간에 부르면 그 요청이 온 세션이다.</summary>
    public PortalSession? Current => _holder.Current;

    public PortalLogger Log => _log;

    public Task<bool> SendAsync(PortalSession session, PortalReply reply, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.IsAlive && ReferenceEquals(session, _holder.Current)
            ? session.SendOrFailAsync(PortalMessages.Response(session.Identity, reply.MessageType, reply.Payload), cancellationToken)
            : Task.FromResult(false);
    }

    public void Write(PortalLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        switch (entry.Severity)
        {
            case PortalLogSeverity.Debug:
                _log.Debug(entry.Text);
                break;
            case PortalLogSeverity.Information:
                _log.Info(entry.Text);
                break;
            default:
                _log.Warn(entry.Text);
                break;
        }
    }

    public void WriteAll(IEnumerable<PortalLogEntry> entries)
    {
        foreach (var entry in entries)
        {
            Write(entry);
        }
    }
}
