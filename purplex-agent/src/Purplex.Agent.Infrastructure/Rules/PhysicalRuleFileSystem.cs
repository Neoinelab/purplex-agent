namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>실제 디스크를 쓰는 <see cref="IRuleFileSystem"/>.</summary>
public sealed class PhysicalRuleFileSystem : IRuleFileSystem
{
    public bool Exists(string path) => File.Exists(path);

    public byte[] ReadAllBytes(string path) => File.ReadAllBytes(path);

    public void WriteAllBytes(string path, byte[] bytes) => File.WriteAllBytes(path, bytes);

    public void Copy(string source, string destination) => File.Copy(source, destination, overwrite: true);

    public void Replace(string source, string destination) => File.Move(source, destination, overwrite: true);

    public void Delete(string path) => File.Delete(path);

    public DateTimeOffset GetLastWriteTime(string path) => new(File.GetLastWriteTimeUtc(path), TimeSpan.Zero);
}
