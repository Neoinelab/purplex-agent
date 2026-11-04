namespace Purplex.Agent.Core.Settings;

/// <summary>기본값 계산에 쓰는 환경 값. Core가 OS를 직접 조회하지 않도록 바깥에서 받는다.</summary>
public sealed record SettingsContext
{
    public required string ProgramDataDirectory { get; init; }

    public required string ProgramFilesDirectory { get; init; }

    public required string MachineName { get; init; }
}
