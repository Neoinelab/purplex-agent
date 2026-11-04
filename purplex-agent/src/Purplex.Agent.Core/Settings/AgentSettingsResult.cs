namespace Purplex.Agent.Core.Settings;

/// <summary>설정 조립 결과. 오류가 있으면 Settings는 null이다. UnknownKeys는 "Agent:키" 이름만 담는다(값은 비밀일 수 있음).</summary>
public sealed record AgentSettingsResult(
    AgentSettings? Settings,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> UnknownKeys);
