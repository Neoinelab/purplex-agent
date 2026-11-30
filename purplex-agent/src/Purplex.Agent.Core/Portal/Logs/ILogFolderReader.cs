namespace Purplex.Agent.Core.Portal.Logs;

public sealed record LogFileEntry(string Name, DateTimeOffset LastWriteTime, long Length);

public sealed record LogTail(IReadOnlyList<string> Lines, long EndPosition);

public sealed record LogAppended(byte[] Bytes, long Length);

public sealed record LogDownloadRead(long FileLength, byte[] Bytes);

/// <summary>로그 폴더 읽기 포트. 읽다 실패하면 IOException 계열 예외를 그대로 던진다(호출한 쪽이 R10·L308로 바꾼다).</summary>
public interface ILogFolderReader
{
    bool FolderExists();

    /// <summary>로그 폴더 바로 아래의 로그 파일(BR-32, .log와 .gz). 하위 폴더는 보지 않는다.</summary>
    IReadOnlyList<LogFileEntry> ListLogFiles();

    /// <summary>압축이 아닌 로그 파일 가운데 이름이 가장 큰 파일(대소문자 무시). 없으면 null.</summary>
    string? RecentLogFile();

    /// <summary>끝에서부터 빈 줄이 아닌 줄을 최대 maxLines개, 파일 순서로. EndPosition은 읽은 순간의 파일 길이.</summary>
    LogTail ReadTail(string fileName, int maxLines);

    /// <summary>position부터 끝까지의 바이트와 그 순간의 파일 길이. position이 길이 이상이면 빈 바이트.</summary>
    LogAppended ReadFrom(string fileName, long position);

    /// <summary>파일을 한 번 열어 많아야 maxBytes의 끝부분 바이트와 파일 길이를 읽는다. 파일이 없으면 null.</summary>
    LogDownloadRead? ReadForDownload(string fileName, long maxBytes);
}
