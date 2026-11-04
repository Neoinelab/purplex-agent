using System.Text;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>날짜별 로그 파일(agent-YYYYMMDD.log)을 읽는다. 파일이 열려 있어도 읽을 수 있게 공유 모드로 연다.</summary>
public static class LogFiles
{
    public static string[] FilesIn(string folder) =>
        Directory.Exists(folder) ? Directory.GetFiles(folder, "agent-*.log") : [];

    public static string[] LinesOf(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, new UTF8Encoding(false));
        return reader.ReadToEnd().Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
    }

    public static string[] AllLinesIn(string folder) =>
        FilesIn(folder).SelectMany(LinesOf).ToArray();
}
