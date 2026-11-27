using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// 규칙 폴더 쓰기를 시험이 정할 때 IOException으로 실패시키는 파일 시스템 감싸개(PORTAL-002 S-17). 읽기와 확인은 실제 디스크를 그대로 쓴다.
/// </summary>
public sealed class FailingRuleFileSystem : IRuleFileSystem
{
    private readonly PhysicalRuleFileSystem _inner = new();

    /// <summary>참이면 쓰기·이름 바꾸기·복사가 IOException으로 실패한다.</summary>
    public bool FailWrites { get; set; }

    public bool Exists(string path) => _inner.Exists(path);

    public byte[] ReadAllBytes(string path) => _inner.ReadAllBytes(path);

    public void WriteAllBytes(string path, byte[] bytes)
    {
        ThrowIfFailing();
        _inner.WriteAllBytes(path, bytes);
    }

    public void Copy(string source, string destination)
    {
        ThrowIfFailing();
        _inner.Copy(source, destination);
    }

    public void Replace(string source, string destination)
    {
        ThrowIfFailing();
        _inner.Replace(source, destination);
    }

    public void Delete(string path) => _inner.Delete(path);

    public DateTimeOffset GetLastWriteTime(string path) => _inner.GetLastWriteTime(path);

    private void ThrowIfFailing()
    {
        if (FailWrites)
        {
            throw new IOException("디스크에 쓸 수 없습니다");
        }
    }
}
