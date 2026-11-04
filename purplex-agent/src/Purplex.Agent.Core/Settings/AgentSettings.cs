namespace Purplex.Agent.Core.Settings;

/// <summary>검증이 끝난 에이전트 설정(Phase 0의 10개 키). 속성 이름은 설정 키 이름과 같다.</summary>
public sealed record AgentSettings
{
    public required string AgentId { get; init; }

    public required ProtectionMode ProtectionMode { get; init; }

    public required string LdapRulesPath { get; init; }

    public required string RpcRulesPath { get; init; }

    public required string RpcPlatformFiltersPath { get; init; }

    public required string LdapHookDllPath { get; init; }

    public required string RpcHookDllPath { get; init; }

    public required AgentLogLevel LogLevel { get; init; }

    public required string LogPath { get; init; }

    public required int MetricsPort { get; init; }
}
