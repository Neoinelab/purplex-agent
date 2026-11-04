using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>다섯 계층을 겹쳐 읽은 결과. 오류가 있으면 Settings가 null이고 LogPath는 오류를 남길 수 있을 때만 채워진다.</summary>
public sealed record LoadedSettings
{
    public AgentSettings? Settings { get; init; }

    public AgentProfile? Profile { get; init; }

    public required IReadOnlyList<string> Errors { get; init; }

    public required IReadOnlyList<string> UnknownKeys { get; init; }

    public string? LogPath { get; init; }
}
