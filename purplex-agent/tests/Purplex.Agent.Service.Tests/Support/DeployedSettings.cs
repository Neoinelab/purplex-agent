using Purplex.Agent.Core.Tests.Contracts;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>저장소에 있는 배포용 appsettings*.json (Purplex.Agent.Service 프로젝트 폴더).</summary>
public static class DeployedSettings
{
    public static readonly string[] FileNames =
    [
        "appsettings.json",
        "appsettings.Local.json",
        "appsettings.Dev.json",
        "appsettings.Production.json",
    ];

    public static string PathOf(string fileName) => Path.Combine(
        ContractSamples.RepositoryRoot(), "purplex-agent", "src", "Purplex.Agent.Service", fileName);

    public static void CopyAllTo(string destinationDirectory)
    {
        foreach (var fileName in FileNames)
        {
            File.Copy(PathOf(fileName), Path.Combine(destinationDirectory, fileName), overwrite: true);
        }
    }
}
