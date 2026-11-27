using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Infrastructure.Portal;

/// <summary>
/// 로그 폴더를 읽는다(PORTAL-003 BR-19·BR-20·BR-32·BR-37). 다른 프로그램이 쓰는 중이어도 읽도록 읽기·쓰기·삭제 공유로 연다.
/// 읽다 실패하면 IO 예외를 그대로 던진다. 이름 틀은 <see cref="LogFileNamePattern"/>이 판단한다.
/// </summary>
public sealed class LogFolderReader : ILogFolderReader
{
    private readonly string _folder;
    private readonly LogFileNamePattern _pattern;

    public LogFolderReader(string logPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(logPath);
        _folder = Path.GetDirectoryName(Path.GetFullPath(logPath)) ?? string.Empty;
        _pattern = LogFileNamePattern.From(logPath);
    }

    public bool FolderExists() => Directory.Exists(_folder);

    public IReadOnlyList<LogFileEntry> ListLogFiles() =>
        [.. new DirectoryInfo(_folder).EnumerateFiles()
            .Where(file => _pattern.Classify(file.Name) != LogFileKind.NotLog)
            .Select(file => new LogFileEntry(file.Name, new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero), file.Length))];

    public string? RecentLogFile() => FolderExists()
        ? new DirectoryInfo(_folder).EnumerateFiles()
            .Select(file => file.Name)
            .Where(name => _pattern.Classify(name) == LogFileKind.Log)
            .OrderByDescending(name => name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault()
        : null;

    public LogTail ReadTail(string fileName, int maxLines)
    {
        using var stream = Open(fileName);
        var length = stream.Length;
        var window = TailWindow.Read(stream, length, maxLines);
        return new LogTail(window, length);
    }

    public LogAppended ReadFrom(string fileName, long position)
    {
        using var stream = Open(fileName);
        var length = stream.Length;
        if (position >= length)
        {
            return new LogAppended([], length);
        }

        stream.Seek(position, SeekOrigin.Begin);
        var bytes = new byte[length - position];
        stream.ReadExactly(bytes);
        return new LogAppended(bytes, length);
    }

    public LogDownloadRead? ReadForDownload(string fileName, long maxBytes)
    {
        var path = Path.Combine(_folder, fileName);
        if (!IsDirectChild(path) || !File.Exists(path))
        {
            return null;
        }

        using var stream = Open(fileName);
        var length = stream.Length;
        var take = Math.Min(length, maxBytes);
        stream.Seek(length - take, SeekOrigin.Begin);
        var bytes = new byte[take];
        stream.ReadExactly(bytes);
        return new LogDownloadRead(length, bytes);
    }

    /// <summary>이름 검사에 빈틈이 있어도 로그 폴더 밖을 읽지 않게 부모 폴더가 로그 폴더와 같은지 한 번 더 본다(BR-36 4).</summary>
    private bool IsDirectChild(string path)
    {
        var parent = Path.GetDirectoryName(Path.GetFullPath(path)) ?? string.Empty;
        return string.Equals(parent.TrimEnd(Path.DirectorySeparatorChar), _folder.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
    }

    private FileStream Open(string fileName) =>
        new(Path.Combine(_folder, fileName), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
}
