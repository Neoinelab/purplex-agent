namespace Purplex.Agent.Core.Portal.Logs;

/// <summary>log_file_list 요청에 로그 파일 목록으로 답한다(BR-31~BR-34).</summary>
public sealed class LogFileListHandler
{
    private const string MessageType = "log_file_list";
    private readonly ILogFolderReader _folder;

    public LogFileListHandler(ILogFolderReader folder)
    {
        _folder = folder;
    }

    public PortalLogReply Handle()
    {
        try
        {
            return List();
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            var warning = new PortalLogEntry(PortalLogSeverity.Warning, PortalLogMessages.ReadFailed(MessageType, failure));
            return new PortalLogReply([PortalLogPayloads.FileListFailure(PortalLogMessages.ReadFailure(failure))], [warning]);
        }
    }

    private PortalLogReply List()
    {
        if (!_folder.FolderExists())
        {
            return new PortalLogReply([PortalLogPayloads.FileListFailure(PortalLogMessages.DirectoryNotFound)], []);
        }

        var files = _folder.ListLogFiles()
            .OrderByDescending(file => file.LastWriteTime)
            .ThenByDescending(file => file.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var sent = new PortalLogEntry(PortalLogSeverity.Information, PortalLogMessages.ListSent(files.Count));
        return new PortalLogReply([PortalLogPayloads.FileList(files)], [sent]);
    }
}
