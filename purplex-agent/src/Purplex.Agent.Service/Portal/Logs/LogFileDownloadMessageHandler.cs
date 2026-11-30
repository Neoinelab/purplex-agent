using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Service.Portal.Logs;

/// <summary>
/// log_file_download를 처리한다. 조각을 하나씩, 조각마다 연결과 서비스 상태를 확인하며 보낸다(PORTAL-003 BR-40·BR-43).
/// 끊기거나 멈추면 남은 조각을 보내지 않고 L312를 남긴다. 느린 회선에서 큰 조각이 10초를 넘을 수 있어 조각 하나의 제한은 2분으로 둔다.
/// </summary>
public sealed class LogFileDownloadMessageHandler : IPortalHandler
{
    public const string MessageType = "log_file_download";

    private static readonly TimeSpan ChunkLimit = TimeSpan.FromMinutes(2);

    private readonly PortalReplies _replies;
    private readonly LogFileDownloadHandler _handler;
    private readonly LogFileNamePattern _pattern;

    public LogFileDownloadMessageHandler(PortalReplies replies, LogFileDownloadHandler handler, LogFileNamePattern pattern)
    {
        _replies = replies;
        _handler = handler;
        _pattern = pattern;
    }

    public async Task<string?> HandleAsync(string content, CancellationToken cancellationToken)
    {
        var session = _replies.Current;
        var reply = _handler.Handle(content);
        _replies.WriteAll(reply.Logs);
        if (session is null)
        {
            return null;
        }

        var name = LogDownloadName.Check(content, _pattern).FileName ?? string.Empty;
        var chunked = reply.Logs.Any(entry => entry.Severity == PortalLogSeverity.Information);
        var job = new DownloadJob(session, new DownloadProgress(name, 0, reply.Payloads.Count), reply.Payloads, chunked);
        await SendAllAsync(job, cancellationToken).ConfigureAwait(false);
        return null;
    }

    private async Task SendAllAsync(DownloadJob job, CancellationToken stop)
    {
        var session = job.Session;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stop, session.LostToken);
        for (var sent = 0; sent < job.Payloads.Count; sent++)
        {
            var delivered = session.IsAlive && !stop.IsCancellationRequested
                && await SendOneAsync(session, job.Payloads[sent], linked.Token).ConfigureAwait(false);
            if (!delivered)
            {
                StopNote(job with { Progress = job.Progress with { Sent = sent } });
                return;
            }
        }
    }

    private static async Task<bool> SendOneAsync(PortalSession session, string payload, CancellationToken token)
    {
        var text = PortalMessages.Response(session.Identity, MessageType, payload);
        return await session.SendOrFailAsync(text, ChunkLimit, token).ConfigureAwait(false);
    }

    // 실패 응답 하나(조각이 없는 경우)는 보내는 도중에 멈춘 것이 아니므로 L312를 남기지 않는다.
    private void StopNote(DownloadJob job)
    {
        if (job.Chunked)
        {
            var cause = job.Session.IsAlive ? "서비스 멈춤" : "포털 연결 끊김";
            _replies.Log.Warn(PortalLogMessages.DownloadStopped(job.Progress, cause));
        }
    }

    /// <summary>한 번의 내려받기: 세션, 진행(파일 이름·보낸 수·전체), 보낼 글자들, 조각 응답인지(실패 응답 하나가 아닌지).</summary>
    private sealed record DownloadJob(PortalSession Session, DownloadProgress Progress, IReadOnlyList<string> Payloads, bool Chunked);
}
