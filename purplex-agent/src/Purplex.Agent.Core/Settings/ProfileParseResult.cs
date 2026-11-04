namespace Purplex.Agent.Core.Settings;

/// <summary>PURPLEX_PROFILE 해석 결과. 올바르면 Profile, 아니면 Error 메시지 하나.</summary>
public sealed record ProfileParseResult(AgentProfile? Profile, string? Error);
