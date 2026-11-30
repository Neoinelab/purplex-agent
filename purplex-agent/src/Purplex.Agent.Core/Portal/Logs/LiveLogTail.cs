using System.Text;

namespace Purplex.Agent.Core.Portal.Logs;

/// <summary>실시간 로그 전송의 위치. 2초마다 Poll로 새 줄을 뽑는다(BR-24~BR-26).</summary>
public sealed class LiveLogTail
{
    private const int MaxLinesPerPoll = 100;
    private static readonly UTF8Encoding Utf8 = new(false);

    public LiveLogTail(string fileName, long position)
    {
        FileName = fileName;
        Position = position;
    }

    public string FileName { get; private set; }

    public long Position { get; private set; }

    /// <summary>새 줄(줄바꿈으로 끝난 줄, 빈 줄 제외, \r 제거, 한 차례 최근 100줄)을 뽑고 위치를 앞으로 보낸다. 읽다 실패하면 예외를 던진다.</summary>
    public IReadOnlyList<string> Poll(ILogFolderReader folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var lines = new List<string>();
        var recent = folder.RecentLogFile();
        if (recent is not null && !string.Equals(recent, FileName, StringComparison.OrdinalIgnoreCase))
        {
            lines.AddRange(DrainOldFile(folder));
            FileName = recent;
            Position = 0;
        }

        lines.AddRange(ReadComplete(folder));
        return lines.Count > MaxLinesPerPoll ? lines.GetRange(lines.Count - MaxLinesPerPoll, MaxLinesPerPoll) : lines;
    }

    private List<string> ReadComplete(ILogFolderReader folder)
    {
        var appended = ReadAppended(folder);
        var end = Array.LastIndexOf(appended.Bytes, (byte)'\n');
        if (end < 0)
        {
            return [];
        }

        Position += end + 1;
        return SplitLines(Utf8.GetString(appended.Bytes, 0, end + 1));
    }

    /// <summary>바뀌기 전 파일에 남은 글자를 줄바꿈이 없어도 한 줄로 본다. 그 파일은 더 쓰이지 않기 때문이다(BR-25).</summary>
    private List<string> DrainOldFile(ILogFolderReader folder)
    {
        try
        {
            return SplitLines(Utf8.GetString(ReadAppended(folder).Bytes));
        }
        catch (IOException)
        {
            return [];
        }
    }

    private LogAppended ReadAppended(ILogFolderReader folder)
    {
        var appended = folder.ReadFrom(FileName, Position);
        if (appended.Length >= Position)
        {
            return appended;
        }

        Position = 0;
        return folder.ReadFrom(FileName, 0);
    }

    private static List<string> SplitLines(string text) =>
        [.. text.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0)];
}
