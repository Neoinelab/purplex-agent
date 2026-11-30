using Purplex.Agent.Service.Bootstrap;

namespace Purplex.Agent.Service.Portal;

/// <summary>토큰 파일 경로. 설정 키로 바꿀 수 없다(BR-5).</summary>
public static class PortalTokenFilePath
{
    public const string FileName = ".portal-token";

    public static string For(ExecutionEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return Path.Combine(environment.ProgramDataDirectory, FileName);
    }
}
