namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>실제 디스크를 쓰는 <see cref="IRuleFileSystem"/>.</summary>
public sealed class PhysicalRuleFileSystem : IRuleFileSystem
{
    public bool Exists(string path) => File.Exists(path);

    public byte[] ReadAllBytes(string path) => File.ReadAllBytes(path);

    /// <summary>규칙 폴더가 아직 없는 첫 배포도 저장할 수 있게 폴더를 만든 뒤 쓴다.</summary>
    public void WriteAllBytes(string path, byte[] bytes)
    {
        if (Path.GetDirectoryName(path) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
        }

        File.WriteAllBytes(path, bytes);
    }

    public void Copy(string source, string destination) => File.Copy(source, destination, overwrite: true);

    public void Replace(string source, string destination) => File.Move(source, destination, overwrite: true);

    public void Delete(string path) => File.Delete(path);

    public DateTimeOffset GetLastWriteTime(string path) => new(File.GetLastWriteTimeUtc(path), TimeSpan.Zero);
}
