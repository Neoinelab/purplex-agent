using System.Text;
using Purplex.Agent.Core.Portal.Logs;

namespace Purplex.Agent.Core.Tests.Fakes.Portal;

/// <summary>메모리 로그 폴더. 파일 이름은 대소문자를 가리지 않고, 이름 판단은 하지 않는다(넣은 파일이 모두 로그 파일이다).</summary>
public sealed class FakeLogFolder : ILogFolderReader
{
    private static readonly DateTimeOffset DefaultTime = new(2026, 11, 19, 0, 0, 0, TimeSpan.Zero);
    private readonly Dictionary<string, (byte[] Bytes, DateTimeOffset Time)> _files = new(StringComparer.OrdinalIgnoreCase);

    public bool Exists { get; set; } = true;

    public void Put(string name, string text, DateTimeOffset? lastWrite = null) =>
        PutBytes(name, new UTF8Encoding(false).GetBytes(text), lastWrite);

    public void PutBytes(string name, byte[] bytes, DateTimeOffset? lastWrite = null) =>
        _files[name] = (bytes, lastWrite ?? DefaultTime);

    public bool FolderExists() => Exists;

    public IReadOnlyList<LogFileEntry> ListLogFiles() =>
        [.. _files.Select(pair => new LogFileEntry(pair.Key, pair.Value.Time, pair.Value.Bytes.Length))];

    public string? RecentLogFile() => _files.Keys
        .Where(name => name.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
        .OrderByDescending(name => name, StringComparer.OrdinalIgnoreCase)
        .FirstOrDefault();

    public LogTail ReadTail(string fileName, int maxLines)
    {
        var bytes = _files[fileName].Bytes;
        var lines = new UTF8Encoding(false).GetString(bytes)
            .Split('\n')
            .Select(line => line.TrimEnd('\r'))
            .Where(line => line.Length > 0)
            .TakeLast(maxLines)
            .ToList();
        return new LogTail(lines, bytes.Length);
    }

    public LogAppended ReadFrom(string fileName, long position)
    {
        var bytes = _files[fileName].Bytes;
        return position >= bytes.Length ? new LogAppended([], bytes.Length) : new LogAppended(bytes[(int)position..], bytes.Length);
    }

    public LogDownloadRead? ReadForDownload(string fileName, long maxBytes)
    {
        if (!_files.TryGetValue(fileName, out var file))
        {
            return null;
        }

        var bytes = file.Bytes;
        return new LogDownloadRead(bytes.Length, bytes.Length <= maxBytes ? bytes : bytes[^(int)maxBytes..]);
    }
}
