using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 운영자는 validate 명령으로 규칙 파일을 검증한다. 대체: 콘솔(문자열), 환경 변수·실행 파일 폴더(주입). 실제 purplex-rules.dll을 쓴다.</summary>
public sealed class ValidateCommandFeature : IDisposable
{
    private readonly AgentHarness _harness;

    public ValidateCommandFeature() => _harness = AgentHarness.WithRulesLibrary();

    // Scenario: AGT-001/S-14 빈 규칙 fixture를 validate하면 통과하고 로그 파일을 만들지 않는다
    [Fact]
    [Trait("Scenario", "AGT-001/S-14")]
    public async Task EmptyRuleFixture_IsAcceptedAndCreatesNoLogFile()
    {
        // Given
        var path = ContractSamples.PathOf("rules/ldap-empty.json");
        GivenLogPathInsideEmptyWorkspace();
        // When
        var exitCode = await WhenValidateRuns(path);
        // Then
        ThenExitCodeIs(0, exitCode);
        ThenOutputLinesAre($"통과: {path}");
        ThenWorkspaceHasNoFiles();
    }

    // Scenario: AGT-001/S-15 빈 파일을 validate하면 거부와 오류 목록을 낸다
    [Fact]
    [Trait("Scenario", "AGT-001/S-15")]
    public async Task ZeroByteFile_IsRejectedWithErrorList()
    {
        // Given
        var path = GivenZeroByteFile("empty.json");
        // When
        var exitCode = await WhenValidateRuns(path);
        // Then
        ThenExitCodeIs(1, exitCode);
        ThenOutputLinesAre($"거부: {path}", "  - offset 0: 문서가 비어 있습니다");
    }

    // Scenario: AGT-001/S-12 실행 파일 폴더에 DLL이 없으면 다른 곳의 DLL을 쓰지 않는다
    [Fact]
    [Trait("Scenario", "AGT-001/S-12")]
    public async Task RulesLibraryMissingFromApplicationFolder_ExitsWithCodeThree()
    {
        // Given
        using var emptyFolderHarness = AgentHarness.WithEmptyApplicationFolder();
        var path = ContractSamples.PathOf("rules/ldap-empty.json");
        var expectedLibraryPath = Path.Combine(emptyFolderHarness.ApplicationDirectory, "purplex-rules.dll");
        // When
        var exitCode = await emptyFolderHarness.RunAsync("validate", path);
        // Then
        Assert.Equal(3, exitCode);
        Assert.StartsWith(
            $"purplex-rules.dll을 불러올 수 없습니다: {expectedLibraryPath} (",
            emptyFolderHarness.Captured.ErrorText,
            StringComparison.Ordinal);
    }

    public void Dispose() => _harness.Dispose();

    private void GivenLogPathInsideEmptyWorkspace() =>
        _harness.EnvironmentVariables["PURPLEX_Agent__LogPath"] = _harness.Workspace.PathOf(Path.Combine("logs", "agent-.log"));

    private string GivenZeroByteFile(string name) => _harness.Workspace.Write(name, string.Empty);

    private Task<int> WhenValidateRuns(string path) => _harness.RunAsync("validate", path);

    private static void ThenExitCodeIs(int expected, int actual) => Assert.Equal(expected, actual);

    private void ThenOutputLinesAre(params string[] expected) => Assert.Equal(expected, _harness.Captured.OutputLines);

    private void ThenWorkspaceHasNoFiles() =>
        Assert.Empty(Directory.GetFiles(_harness.Workspace.Root, "*", SearchOption.AllDirectories));
}
