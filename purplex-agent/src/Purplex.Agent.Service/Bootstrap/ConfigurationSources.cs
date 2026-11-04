namespace Purplex.Agent.Service.Bootstrap;

/// <summary>다섯 계층을 만드는 데 필요한 입력. ProfileName이 null이면 프로필 파일 계층을 건너뛴다.</summary>
internal sealed record ConfigurationSources
{
    public required string ApplicationDirectory { get; init; }

    public string? ProfileName { get; init; }

    public required IReadOnlyDictionary<string, string?> EnvironmentValues { get; init; }

    public required IReadOnlyList<string> CommandLineArguments { get; init; }
}
