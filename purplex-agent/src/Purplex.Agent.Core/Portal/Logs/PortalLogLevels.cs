using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Portal.Logs;

/// <summary>포털의 수준 글자와 에이전트 수준 사이의 바꿈(BR-8·BR-9).</summary>
public static class PortalLogLevels
{
    public static bool TryRead(string? text, out AgentLogLevel level)
    {
        var found = text?.ToUpperInvariant() switch
        {
            "ERROR" => AgentLogLevel.Error,
            "WARN" or "WARNING" => AgentLogLevel.Warning,
            "INFO" or "INFORMATION" => AgentLogLevel.Information,
            "DEBUG" => AgentLogLevel.Debug,
            _ => (AgentLogLevel?)null,
        };
        level = found ?? AgentLogLevel.Information;
        return found is not null;
    }

    public static string Text(AgentLogLevel level) => level switch
    {
        AgentLogLevel.Debug => "DEBUG",
        AgentLogLevel.Information => "INFO",
        AgentLogLevel.Warning => "WARN",
        _ => "ERROR",
    };
}
