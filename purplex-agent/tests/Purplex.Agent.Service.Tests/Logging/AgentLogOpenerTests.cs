using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Logging;
using Purplex.Agent.Service.Tests.Fakes;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Logging;

/// <summary>심각 수준 로그가 주 로그 파일에 남는 모양(PIPE-001 BR-69).</summary>
public sealed class AgentLogOpenerTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    // Scenario: PIPE-001/S-66 심각 수준 로그는 주 로그 파일에 [FTL]로 남는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-66")]
    public void Critical_InformationLevel_WritesFtlLine()
    {
        using var console = new CapturedConsole();
        var folder = _temp.CreateDirectory("logs");
        using (var session = new AgentLogOpener(console.Streams, TimeProvider.System).Open(Path.Combine(folder, "agent-.log"), AgentLogLevel.Information))
        {
            new SerilogAgentLog(session.Logger).Critical("시험 심각 문구");
        }

        var lines = LogFiles.AllLinesIn(folder);

        Assert.EndsWith("[FTL] 시험 심각 문구", lines[^1], StringComparison.Ordinal);
    }
}
