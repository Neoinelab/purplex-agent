using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>실제 파일 시스템을 감싸되 수정 시각만 고정 값으로 돌려주는 대역. 규칙의 기본 갱신 시각을 시험이 정하려는 것이다.</summary>
public sealed class FixedTimeFileSystem : IRuleFileSystem
{
    private readonly PhysicalRuleFileSystem _inner = new();
    private readonly DateTimeOffset _modified;

    public FixedTimeFileSystem(DateTimeOffset modified)
    {
        _modified = modified;
    }

    public bool Exists(string path) => _inner.Exists(path);

    public byte[] ReadAllBytes(string path) => _inner.ReadAllBytes(path);

    public void WriteAllBytes(string path, byte[] bytes) => _inner.WriteAllBytes(path, bytes);

    public void Copy(string source, string destination) => _inner.Copy(source, destination);

    public void Replace(string source, string destination) => _inner.Replace(source, destination);

    public void Delete(string path) => _inner.Delete(path);

    public DateTimeOffset GetLastWriteTime(string path) => _modified;
}
