namespace Purplex.Agent.Core.Portal.Logs;

public sealed record LogDownloadNameCheck(string? FileName, string? Failure);

public static class LogDownloadName
{
    private const int MaxNameLength = 255;

    /// <summary>BR-36의 1~3 검사(파일 시스템을 건드리지 않음). 실패하면 FileName이 null이고 Failure가 R7·R8 문구.</summary>
    public static LogDownloadNameCheck Check(string content, LogFileNamePattern pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var name = LogRequestContent.Text(content, "fileName");
        if (string.IsNullOrEmpty(name))
        {
            return new LogDownloadNameCheck(null, PortalLogMessages.FileNameRequired);
        }

        var acceptable = !HasForbiddenPart(name) && pattern.Classify(name) != LogFileKind.NotLog;
        return acceptable ? new LogDownloadNameCheck(name, null) : new LogDownloadNameCheck(null, PortalLogMessages.InvalidPath(name));
    }

    private static bool HasForbiddenPart(string name) =>
        name.Length > MaxNameLength
        || name is "." or ".."
        || name.Any(character => character is '\\' or '/' or ':' || char.IsControl(character));
}
