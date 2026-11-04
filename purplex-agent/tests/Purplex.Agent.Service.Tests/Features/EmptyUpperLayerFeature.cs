using System.Text.Json;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 위 파일 계층의 빈 값·null은 아래 계층 값을 덮고 설정 오류가 된다. 대체: 실행 파일 폴더(임시).</summary>
public sealed class EmptyUpperLayerFeature : IDisposable
{
    private static readonly Dictionary<string, (string Lower, string UpperJson, string ExpectedMessage)> Examples = new()
    {
        ["AgentId"] = ("base", "\"\"", "설정 오류: Agent:AgentId 값 ''이(가) 올바르지 않습니다 (허용: auto 또는 비어 있지 않은 이름)"),
        ["ProtectionMode"] = ("Ldap", "null", "설정 오류: Agent:ProtectionMode 값 ''이(가) 올바르지 않습니다 (허용: Ldap, Rpc, Both)"),
        ["LogPath"] = (@"C:\x\a.log", "\"\"", "설정 오류: Agent:LogPath 값 ''이(가) 올바르지 않습니다 (허용: 절대 경로)"),
    };

    private readonly AgentHarness _harness = AgentHarness.WithEmptyApplicationFolder();

    // Scenario: AGT-001/S-39 위 파일 계층의 빈 값·null은 아래 계층 값을 덮고 설정 오류가 된다
    [Theory]
    [Trait("Scenario", "AGT-001/S-39")]
    [InlineData("AgentId")]
    [InlineData("ProtectionMode")]
    [InlineData("LogPath")]
    public void EmptyOrNullInOverrideFile_ReplacesBaseFileValueAndIsASettingsError(string key)
    {
        // Given
        var example = Examples[key];
        GivenBaseFileValue(key, example.Lower);
        GivenOverrideFileJsonValue(key, example.UpperJson);
        // When
        var loaded = WhenSettingsAreLoaded();
        // Then
        var message = Assert.Single(loaded.Errors);
        Assert.Equal(example.ExpectedMessage, message);
    }

    public void Dispose() => _harness.Dispose();

    private void GivenBaseFileValue(string key, string value) =>
        _harness.Workspace.Write("app/appsettings.json", $$"""{ "Agent": { "{{key}}": {{JsonSerializer.Serialize(value)}} } }""");

    private void GivenOverrideFileJsonValue(string key, string jsonValue) =>
        _harness.Workspace.Write("app/appsettings.override.json", $$"""{ "Agent": { "{{key}}": {{jsonValue}} } }""");

    private LoadedSettings WhenSettingsAreLoaded() => SettingsLoader.Load(_harness.CreateEnvironment(), []);
}
