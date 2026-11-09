namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>규칙 파일 저장에 필요한 파일 시스템 동작만 모은 포트. 저장 도중 실패를 시험에서 만들어 내려고 나눴다.</summary>
public interface IRuleFileSystem
{
    bool Exists(string path);

    byte[] ReadAllBytes(string path);

    void WriteAllBytes(string path, byte[] bytes);

    void Copy(string source, string destination);

    /// <summary>목적지가 있어도 덮어쓰며 한 번에 바꾼다.</summary>
    void Replace(string source, string destination);

    void Delete(string path);

    DateTimeOffset GetLastWriteTime(string path);
}
