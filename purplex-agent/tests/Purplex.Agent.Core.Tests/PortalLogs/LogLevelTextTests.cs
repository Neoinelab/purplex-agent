using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.PortalLogs;

/// <summary>포털의 수준 글자와 에이전트 수준 사이의 바꿈(PORTAL-003 BR-8·BR-9).</summary>
public sealed class LogLevelTextTests
{
    // Scenario: PORTAL-003/S-01 포털이 보낸 수준 글자를 에이전트 수준으로 읽는다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-01")]
    [InlineData("ERROR", AgentLogLevel.Error)]
    [InlineData("warn", AgentLogLevel.Warning)]
    [InlineData("WARNING", AgentLogLevel.Warning)]
    [InlineData("Info", AgentLogLevel.Information)]
    [InlineData("INFORMATION", AgentLogLevel.Information)]
    [InlineData("debug", AgentLogLevel.Debug)]
    public void TryRead_AllowedText_ReturnsAgentLevel(string text, AgentLogLevel expected)
    {
        var read = PortalLogLevels.TryRead(text, out var level);

        Assert.True(read);
        Assert.Equal(expected, level);
    }

    // Scenario: PORTAL-003/S-01 포털이 보낸 수준 글자를 에이전트 수준으로 읽는다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-01")]
    [InlineData("TRACE")]
    [InlineData("VERBOSE")]
    [InlineData("FATAL")]
    public void TryRead_TextNotInTable_IsNotAllowed(string text)
    {
        var read = PortalLogLevels.TryRead(text, out _);

        Assert.False(read);
    }

    // Scenario: PORTAL-003/S-02 에이전트 수준을 포털 글자로 적는다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-02")]
    [InlineData(AgentLogLevel.Debug, "DEBUG")]
    [InlineData(AgentLogLevel.Information, "INFO")]
    [InlineData(AgentLogLevel.Warning, "WARN")]
    [InlineData(AgentLogLevel.Error, "ERROR")]
    public void Text_AgentLevel_IsPortalSpelling(AgentLogLevel level, string expected)
    {
        var text = PortalLogLevels.Text(level);

        Assert.Equal(expected, text);
    }
}
