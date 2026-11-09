using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Infrastructure.Files;

/// <summary>디스크에 파일이 있는지 묻는다(BR-32).</summary>
public sealed class PhysicalFileProbe : IFileProbe
{
    public bool Exists(string path) => File.Exists(path);
}
