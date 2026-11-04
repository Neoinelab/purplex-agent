using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 호스트는 설정 오류면 시작하지 않고, 모르는 설정 키는 이름만 경고한다. 대체: 환경 변수·실행 파일 폴더·콘솔(주입). 호스트는 프로세스 안에서 시작한다.</summary>
public sealed class HostSettingsFeature : IDisposable
{
    private const string TokenValue = "tok-3f9a-secret";
    private const string KeyValue = "key-77b1-secret";

    private readonly AgentHarness _harness = AgentHarness.WithEmptyApplicationFolder();

    // Scenario: AGT-001/S-23 호스트는 설정 오류면 시작하지 않고 종료 코드 1로 끝난다
    [Fact]
    [Trait("Scenario", "AGT-001/S-23")]
    public async Task InvalidSetting_DoesNotStartAndExitsWithCodeOne()
    {
        // Given
        GivenLogFolder();
        GivenEnvironmentVariable("PURPLEX_Agent__ProtectionMode", "All");
        // When
        var exitCode = await WhenHostRuns();
        // Then
        Assert.Equal(1, exitCode);
        ThenLogHasLineEndingWith("[ERR] 설정 오류: Agent:ProtectionMode 값 'All'이(가) 올바르지 않습니다 (허용: Ldap, Rpc, Both)");
        Assert.DoesNotContain(LogLines(), line => line.Contains("에이전트를 시작합니다", StringComparison.Ordinal));
    }

    // Scenario: AGT-001/S-24 모르는 키는 이름만 경고하고 값은 어디에도 남기지 않는다
    [Fact]
    [Trait("Scenario", "AGT-001/S-24")]
    public async Task UnknownSettingKeys_AreWarnedByNameAndTheirValuesAreNeverWritten()
    {
        // Given
        GivenLogFolder();
        _harness.Workspace.Write("app/appsettings.override.json", $$"""{ "Agent": { "PortalToken": "{{TokenValue}}" } }""");
        GivenEnvironmentVariable("PURPLEX_Agent__ClientKey", KeyValue);
        // When
        var exitCode = await WhenHostRuns();
        // Then
        Assert.Equal(0, exitCode);
        ThenLogHasLineEndingWith("[WRN] 알 수 없는 설정 키를 무시합니다: Agent:PortalToken");
        ThenLogHasLineEndingWith("[WRN] 알 수 없는 설정 키를 무시합니다: Agent:ClientKey");
        ThenNoSecretAppearsAnywhere();
    }

    public void Dispose() => _harness.Dispose();

    private void GivenLogFolder() =>
        GivenEnvironmentVariable("PURPLEX_Agent__LogPath", _harness.Workspace.PathOf(Path.Combine("logs", "agent-.log")));

    private void GivenEnvironmentVariable(string name, string value) => _harness.EnvironmentVariables[name] = value;

    private Task<int> WhenHostRuns() => _harness.RunHostUntilStoppedAsync();

    private string[] LogLines() => LogFiles.AllLinesIn(_harness.Workspace.PathOf("logs"));

    private void ThenLogHasLineEndingWith(string expectedEnding) =>
        Assert.Contains(LogLines(), line => line.EndsWith(expectedEnding, StringComparison.Ordinal));

    private void ThenNoSecretAppearsAnywhere()
    {
        var everything = string.Join('\n', LogLines()) + _harness.Captured.OutputText + _harness.Captured.ErrorText;
        Assert.DoesNotContain(TokenValue, everything, StringComparison.Ordinal);
        Assert.DoesNotContain(KeyValue, everything, StringComparison.Ordinal);
    }
}
