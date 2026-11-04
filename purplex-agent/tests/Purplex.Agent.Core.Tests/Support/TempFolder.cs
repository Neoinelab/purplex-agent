using System.Text;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>테스트마다 새로 만드는 임시 폴더. Dispose에서 지운다. Service.Tests도 이 파일을 링크해서 쓴다.</summary>
public sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "purplex-tests-" + Guid.NewGuid().ToString("N"))).FullName;
    }

    public string Root { get; }

    public string PathOf(string relativePath) => Path.Combine(Root, relativePath);

    public string CreateDirectory(string relativePath) => Directory.CreateDirectory(PathOf(relativePath)).FullName;

    /// <summary>BOM 없는 UTF-8로 쓴다. 필요한 하위 폴더를 만든다.</summary>
    public string Write(string relativePath, string content)
    {
        var path = PathOf(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // 임시 폴더 정리 실패가 테스트 결과를 바꾸지 않게 한다.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
