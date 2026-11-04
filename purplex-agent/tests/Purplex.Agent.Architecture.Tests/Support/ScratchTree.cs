using System.Text;

namespace Purplex.Agent.Architecture.Tests.Support;

/// <summary>대상 찾기 테스트용 가짜 저장소 폴더. 테스트마다 새로 만들고 Dispose에서 지운다.</summary>
public sealed class ScratchTree : IDisposable
{
    public ScratchTree()
    {
        Root = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "purplex-arch-" + Guid.NewGuid().ToString("N"))).FullName;
    }

    public string Root { get; }

    public string Folder(string relativePath) => Directory.CreateDirectory(Path.Combine(Root, relativePath)).FullName;

    public void Write(string relativePath, string content)
    {
        var path = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // 정리 실패가 테스트 결과를 바꾸지 않게 한다.
        }
        catch (UnauthorizedAccessException)
        {
            // 위와 같다.
        }
    }
}
