namespace Purplex.Agent.Core.InstallSetup;

/// <summary>setup이 쓰는 폴더 세 곳. 실제 위치는 Service가 정하고 Core는 글자만 받는다.</summary>
public sealed record SetupPaths
{
    public required string ProgramDataDirectory { get; init; }

    public required string InstallDirectory { get; init; }

    public required string SymbolCacheDirectory { get; init; }
}
