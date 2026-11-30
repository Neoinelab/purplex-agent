namespace Purplex.Agent.Core.Portal.Logs;

public enum LogFileKind
{
    NotLog,
    Log,
    Compressed,
}

/// <summary>LogPath의 파일 이름 틀(예: agent-.log)로 로그 파일인지 판단한다(BR-32). 비교는 대소문자를 가리지 않는다.</summary>
public sealed class LogFileNamePattern
{
    private const string CompressedSuffix = ".gz";
    private readonly string _prefix;
    private readonly string _extension;

    private LogFileNamePattern(string prefix, string extension)
    {
        _prefix = prefix;
        _extension = extension;
    }

    public static LogFileNamePattern From(string logPath)
    {
        ArgumentNullException.ThrowIfNull(logPath);
        return new LogFileNamePattern(Path.GetFileNameWithoutExtension(logPath), Path.GetExtension(logPath));
    }

    public LogFileKind Classify(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        if (!fileName.StartsWith(_prefix, StringComparison.OrdinalIgnoreCase))
        {
            return LogFileKind.NotLog;
        }

        if (HasMiddle(fileName, _extension) && fileName.EndsWith(_extension, StringComparison.OrdinalIgnoreCase))
        {
            return LogFileKind.Log;
        }

        var compressed = _extension + CompressedSuffix;
        return HasMiddle(fileName, compressed) && fileName.EndsWith(compressed, StringComparison.OrdinalIgnoreCase)
            ? LogFileKind.Compressed
            : LogFileKind.NotLog;
    }

    private bool HasMiddle(string fileName, string suffix) => fileName.Length - _prefix.Length - suffix.Length >= 1;
}
