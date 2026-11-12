using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 운영자는 도움말을 보고, 잘못된 명령은 종료 코드 2와 안내를 받는다. 대체: 콘솔(문자열). 실제 purplex-rules.dll을 쓴다.</summary>
public sealed class UsageAndHelpFeature : IDisposable
{
    // injection은 RPC-002 BR-30, filters는 RPC-005 BR-48이 만든 명령이라 도움말에 나온다(AGT-001 BR-17의 예외).
    private static readonly string[] PhaseLaterCommands = ["offsets", "status"];

    private readonly AgentHarness _harness = AgentHarness.WithRulesLibrary();

    // Scenario: AGT-001/S-16 사용 오류와 읽을 수 없는 파일은 종료 코드 2다
    [Theory]
    [Trait("Scenario", "AGT-001/S-16")]
    [InlineData("validate")]
    [InlineData("validate a.json b.json")]
    public async Task ValidateWithWrongArgumentCount_ExitsWithCodeTwoAndUsageLine(string commandLine)
    {
        // Given
        var arguments = commandLine.Split(' ');
        // When
        var exitCode = await WhenRun(arguments);
        // Then
        Assert.Equal(2, exitCode);
        Assert.Contains("사용법: purplex-agent validate <파일>", _harness.Captured.ErrorText, StringComparison.Ordinal);
    }

    // Scenario: AGT-001/S-16 사용 오류와 읽을 수 없는 파일은 종료 코드 2다
    [Fact]
    [Trait("Scenario", "AGT-001/S-16")]
    public async Task ValidateWithMissingFile_ExitsWithCodeTwoAndReadFailureLine()
    {
        // Given
        var missing = _harness.Workspace.PathOf("missing.json");
        // When
        var exitCode = await WhenRun("validate", missing);
        // Then
        Assert.Equal(2, exitCode);
        Assert.Contains($"파일을 읽을 수 없습니다: {missing} (", _harness.Captured.ErrorText, StringComparison.Ordinal);
    }

    // Scenario: AGT-001/S-17 도움말과 알 수 없는 명령
    [Theory]
    [Trait("Scenario", "AGT-001/S-17")]
    [InlineData("--help")]
    [InlineData("-h")]
    public async Task Help_PrintsUsageToStandardOutputWithExitCodeZero(string argument)
    {
        // Given
        // When
        var exitCode = await WhenRun(argument);
        // Then
        Assert.Equal(0, exitCode);
        Assert.StartsWith("사용법:", _harness.Captured.OutputLines[0], StringComparison.Ordinal);
        Assert.Contains("validate <파일>", _harness.Captured.OutputText, StringComparison.Ordinal);
        ThenNoLaterPhaseCommandIsMentioned();
    }

    // Scenario: AGT-001/S-17 도움말과 알 수 없는 명령
    [Fact]
    [Trait("Scenario", "AGT-001/S-17")]
    public async Task UnknownCommand_ExitsWithCodeTwoAndNamesTheCommand()
    {
        // Given
        // When
        var exitCode = await WhenRun("bogus");
        // Then
        Assert.Equal(2, exitCode);
        Assert.Contains("알 수 없는 명령입니다: bogus", _harness.Captured.ErrorText, StringComparison.Ordinal);
        ThenNoLaterPhaseCommandIsMentioned();
    }

    public void Dispose() => _harness.Dispose();

    private Task<int> WhenRun(params string[] arguments) => _harness.RunAsync(arguments);

    private void ThenNoLaterPhaseCommandIsMentioned()
    {
        var everything = _harness.Captured.OutputText + _harness.Captured.ErrorText;
        Assert.All(PhaseLaterCommands, word => Assert.DoesNotContain(word, everything, StringComparison.Ordinal));
    }
}
