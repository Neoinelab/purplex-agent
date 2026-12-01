using Purplex.Agent.Core.Health;

namespace Purplex.Agent.Infrastructure.Health;

/// <summary>
/// 상태 파일 쓰기(HEALTH-001 BR-28). <c>status</c> 명령이 반쯤 쓴 파일을 읽지 않도록 같은 폴더의 임시 파일에 다 쓰고
/// 디스크에 내려 쓴 뒤 이름을 바꿔 통째로 바꾼다. 실패하면 옛 파일을 그대로 두고 임시 파일을 지운 뒤 예외를 그대로 던진다.
/// </summary>
public sealed class AgentStatusFile : IAgentStatusFile
{
    private const string TempSuffix = ".tmp";

    public AgentStatusFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Path = path;
    }

    public string Path { get; }

    public void Replace(Stream content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var folder = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        var temp = Path + TempSuffix;
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                content.CopyTo(stream);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temp, Path, overwrite: true);
        }
        catch
        {
            DeleteQuietly(temp);
            throw;
        }
    }

    // 임시 파일을 못 지워도 원래 실패 원인을 가리지 않는다. 다음 쓰기가 같은 이름을 덮어쓴다.
    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 위 설명대로 무시한다.
        }
    }
}
