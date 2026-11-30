namespace Purplex.Agent.Core.Portal.Logs;

/// <summary>log_runtime 응답과, 성공했을 때 시작할 실시간 전송의 위치(Live). Live가 null이면 전송을 시작하지 않는다.</summary>
public sealed record LogRuntimeReply(PortalLogReply Reply, LiveLogTail? Live);

/// <summary>log_runtime 요청에 최근 줄로 답한다(BR-18~BR-23).</summary>
public sealed class LogRuntimeHandler
{
    private const string MessageType = "log_runtime";
    private readonly ILogFolderReader _folder;

    public LogRuntimeHandler(ILogFolderReader folder)
    {
        _folder = folder;
    }

    public LogRuntimeReply Handle(string content)
    {
        var request = LogRuntimeRequest.Read(content);
        if (request.Failure is not null)
        {
            return Answer(PortalLogPayloads.RuntimeFailure(request.Failure), []);
        }

        try
        {
            return Read(request.Lines);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            var warning = new PortalLogEntry(PortalLogSeverity.Warning, PortalLogMessages.ReadFailed(MessageType, failure));
            return Answer(PortalLogPayloads.RuntimeFailure(PortalLogMessages.ReadFailure(failure)), [warning]);
        }
    }

    private LogRuntimeReply Read(int lines)
    {
        var recent = _folder.FolderExists() ? _folder.RecentLogFile() : null;
        if (recent is null)
        {
            return Answer(PortalLogPayloads.NoLogFiles(), []);
        }

        var tail = _folder.ReadTail(recent, lines);
        var started = new PortalLogEntry(PortalLogSeverity.Information, PortalLogMessages.LiveStarted(recent, tail.Lines.Count));
        return new LogRuntimeReply(new PortalLogReply([PortalLogPayloads.RuntimeLines(tail.Lines)], [started]), new LiveLogTail(recent, tail.EndPosition));
    }

    private static LogRuntimeReply Answer(string payload, IReadOnlyList<PortalLogEntry> logs) =>
        new(new PortalLogReply([payload], logs), null);
}
