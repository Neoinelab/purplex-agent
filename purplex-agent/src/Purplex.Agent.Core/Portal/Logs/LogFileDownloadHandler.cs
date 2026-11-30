namespace Purplex.Agent.Core.Portal.Logs;

/// <summary>log_file_download 요청에 파일 조각들로 답한다(BR-35~BR-42). 폴더 밖 경로 검사(BR-36 4)는 폴더 읽기 포트가 맡는다.</summary>
public sealed class LogFileDownloadHandler
{
    private const string MessageType = "log_file_download";
    private const long SendLimit = 10485760;
    private readonly ILogFolderReader _folder;
    private readonly LogFileNamePattern _pattern;

    public LogFileDownloadHandler(ILogFolderReader folder, LogFileNamePattern pattern)
    {
        _folder = folder;
        _pattern = pattern;
    }

    public PortalLogReply Handle(string content)
    {
        var check = LogDownloadName.Check(content, _pattern);
        if (check.FileName is not { } name)
        {
            return Reject(check.Failure!);
        }

        try
        {
            return Send(name);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            var warning = new PortalLogEntry(PortalLogSeverity.Warning, PortalLogMessages.ReadFailed(MessageType, failure));
            return new PortalLogReply([PortalLogPayloads.DownloadFailure(PortalLogMessages.ReadFailure(failure))], [warning]);
        }
    }

    private PortalLogReply Send(string name)
    {
        var read = _folder.ReadForDownload(name, SendLimit);
        if (read is null)
        {
            return Reject(PortalLogMessages.FileNotFound(name));
        }

        if (read.FileLength > SendLimit && _pattern.Classify(name) == LogFileKind.Compressed)
        {
            return Reject(PortalLogMessages.FileTooLarge(name, read.FileLength));
        }

        var chunks = LogChunks.Split(read.Bytes);
        var started = new PortalLogEntry(PortalLogSeverity.Information, PortalLogMessages.DownloadStarted(name, read.Bytes.Length, chunks.Count));
        return new PortalLogReply([.. chunks.Select(PortalLogPayloads.Chunk)], [started]);
    }

    private static PortalLogReply Reject(string message)
    {
        var warning = new PortalLogEntry(PortalLogSeverity.Warning, PortalLogMessages.DownloadRejected(message));
        return new PortalLogReply([PortalLogPayloads.DownloadFailure(message)], [warning]);
    }
}
