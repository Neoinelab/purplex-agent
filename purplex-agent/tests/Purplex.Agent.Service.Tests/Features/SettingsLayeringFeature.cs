using Purplex.Agent.Core.Settings;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

public enum SettingsLayer
{
    BaseFile = 1,
    ProfileFile = 2,
    OverrideFile = 3,
    EnvironmentVariable = 4,
    CommandLine = 5,
}

/// <summary>Feature: 에이전트는 설정을 정해진 다섯 출처로 겹쳐 읽고 프로필로 MetricsPort를 정한다. 대체: 환경 변수·실행 파일 폴더(주입).</summary>
public sealed class SettingsLayeringFeature : IDisposable
{
    private readonly AgentHarness _harness = AgentHarness.WithEmptyApplicationFolder();

    // Scenario: AGT-001/S-19 뒤 계층이 앞 계층을 덮는다
    [Theory]
    [Trait("Scenario", "AGT-001/S-19")]
    [InlineData(SettingsLayer.BaseFile, 1001)]
    [InlineData(SettingsLayer.ProfileFile, 1002)]
    [InlineData(SettingsLayer.OverrideFile, 1003)]
    [InlineData(SettingsLayer.EnvironmentVariable, 1004)]
    [InlineData(SettingsLayer.CommandLine, 1005)]
    public void LaterLayer_OverridesEarlierLayers(SettingsLayer lastLayer, int expectedPort)
    {
        // Given
        var arguments = GivenMetricsPortInLayersUpTo(lastLayer);
        GivenEnvironmentVariable("PURPLEX_PROFILE", "Dev");
        // When
        var loaded = WhenSettingsAreLoaded(arguments);
        // Then
        ThenMetricsPortIs(expectedPort, loaded);
    }

    // Scenario: AGT-001/S-20 정해진 다섯 출처 밖의 설정은 반영되지 않는다
    [Fact]
    [Trait("Scenario", "AGT-001/S-20")]
    public void SourcesOutsideTheFiveLayers_AreNotApplied()
    {
        // Given
        _harness.Workspace.Write("app/appsettings.Development.json", """{ "Agent": { "MetricsPort": 1234 } }""");
        GivenEnvironmentVariable("DOTNET_ENVIRONMENT", "Development");
        GivenEnvironmentVariable("Agent__MetricsPort", "4321");
        // When
        var loaded = WhenSettingsAreLoaded();
        // Then
        ThenMetricsPortIs(9101, loaded);
    }

    // Scenario: AGT-001/S-21 프로필이 MetricsPort를 정한다
    [Theory]
    [Trait("Scenario", "AGT-001/S-21")]
    [InlineData(null, AgentProfile.Local, 9101)]
    [InlineData("", AgentProfile.Local, 9101)]
    [InlineData("Dev", AgentProfile.Dev, 9101)]
    [InlineData("Production", AgentProfile.Production, 0)]
    [InlineData("production", AgentProfile.Production, 0)]
    public void Profile_SelectsMetricsPortFromDeployedProfileFile(string? profileVariable, AgentProfile expectedProfile, int expectedPort)
    {
        // Given
        DeployedSettings.CopyAllTo(_harness.ApplicationDirectory);
        GivenProfileVariable(profileVariable);
        // When
        var loaded = WhenSettingsAreLoaded();
        // Then
        Assert.Empty(loaded.Errors);
        Assert.Equal(expectedProfile, loaded.Profile);
        ThenMetricsPortIs(expectedPort, loaded);
    }

    // Scenario: AGT-001/S-21 프로필이 MetricsPort를 정한다
    [Fact]
    [Trait("Scenario", "AGT-001/S-21")]
    public void UnknownProfile_IsASettingsError()
    {
        // Given
        DeployedSettings.CopyAllTo(_harness.ApplicationDirectory);
        GivenProfileVariable("Staging");
        // When
        var loaded = WhenSettingsAreLoaded();
        // Then
        var message = Assert.Single(loaded.Errors);
        Assert.Equal("설정 오류: PURPLEX_PROFILE 값 'Staging'이(가) 올바르지 않습니다 (허용: Local, Dev, Production)", message);
    }

    public void Dispose() => _harness.Dispose();

    private string[] GivenMetricsPortInLayersUpTo(SettingsLayer lastLayer)
    {
        if (lastLayer >= SettingsLayer.BaseFile)
        {
            WritePortFile("appsettings.json", 1001);
        }

        if (lastLayer >= SettingsLayer.ProfileFile)
        {
            WritePortFile("appsettings.Dev.json", 1002);
        }

        if (lastLayer >= SettingsLayer.OverrideFile)
        {
            WritePortFile("appsettings.override.json", 1003);
        }

        if (lastLayer >= SettingsLayer.EnvironmentVariable)
        {
            GivenEnvironmentVariable("PURPLEX_Agent__MetricsPort", "1004");
        }

        return lastLayer >= SettingsLayer.CommandLine ? ["--Agent:MetricsPort=1005"] : [];
    }

    private void WritePortFile(string fileName, int port) =>
        _harness.Workspace.Write($"app/{fileName}", $$"""{ "Agent": { "MetricsPort": {{port}} } }""");

    private void GivenEnvironmentVariable(string name, string value) => _harness.EnvironmentVariables[name] = value;

    private void GivenProfileVariable(string? value)
    {
        if (value is not null)
        {
            GivenEnvironmentVariable("PURPLEX_PROFILE", value);
        }
    }

    private LoadedSettings WhenSettingsAreLoaded(params string[] commandLineArguments) =>
        SettingsLoader.Load(_harness.CreateEnvironment(), commandLineArguments);

    private static void ThenMetricsPortIs(int expected, LoadedSettings loaded)
    {
        Assert.NotNull(loaded.Settings);
        Assert.Equal(expected, loaded.Settings.MetricsPort);
    }
}
