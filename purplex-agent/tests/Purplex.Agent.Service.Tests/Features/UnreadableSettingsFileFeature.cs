using System.Security.AccessControl;
using System.Security.Principal;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

public enum UnreadableState
{
    BrokenJson = 1,
    ReadDeniedByAcl = 2,
}

/// <summary>Feature: 읽을 수 없는 설정 파일은 파일 경로만 담은 설정 오류로 알린다. 대체: 실행 파일 폴더(임시), 환경 변수(주입).</summary>
public sealed class UnreadableSettingsFileFeature : IDisposable
{
    private const string BrokenContent = "{\"Agent\": {\"AgentId\": \"secret-x\"";

    private readonly AgentHarness _harness = AgentHarness.WithEmptyApplicationFolder();
    private string? _securedPath;

    // Scenario: AGT-001/S-38 읽을 수 없는 설정 파일은 경로만 담은 설정 오류다
    [Theory]
    [Trait("Scenario", "AGT-001/S-38")]
    [InlineData(UnreadableState.BrokenJson)]
    [InlineData(UnreadableState.ReadDeniedByAcl)]
    public void UnreadableOverrideFile_IsASettingsErrorWithPathOnly(UnreadableState state)
    {
        // Given
        var overridePath = GivenOverrideFile(state);
        // When
        var loaded = WhenSettingsAreLoaded();
        // Then
        ThenSingleErrorNamesOnlyThePath(loaded, overridePath);
    }

    public void Dispose()
    {
        RestoreAccess();
        _harness.Dispose();
    }

    private string GivenOverrideFile(UnreadableState state)
    {
        var content = state == UnreadableState.BrokenJson ? BrokenContent : """{ "Agent": { "MetricsPort": 1003 } }""";
        var path = _harness.Workspace.Write("app/appsettings.override.json", content);
        if (state == UnreadableState.ReadDeniedByAcl)
        {
            DenyReadForCurrentUser(path);
        }

        return Path.GetFullPath(path);
    }

    private void DenyReadForCurrentUser(string path)
    {
        var file = new FileInfo(path);
        _securedPath = path;
        var denied = file.GetAccessControl();
        denied.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ReadData, AccessControlType.Deny));
        file.SetAccessControl(denied);
    }

    // 임시 폴더 정리가 막히지 않도록 거부 규칙을 되돌린다.
    private void RestoreAccess()
    {
        if (_securedPath is null)
        {
            return;
        }

        var file = new FileInfo(_securedPath);
        var current = file.GetAccessControl();
        current.RemoveAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ReadData, AccessControlType.Deny));
        file.SetAccessControl(current);
    }

    private LoadedSettings WhenSettingsAreLoaded() => SettingsLoader.Load(_harness.CreateEnvironment(), []);

    private static void ThenSingleErrorNamesOnlyThePath(LoadedSettings loaded, string overridePath)
    {
        var message = Assert.Single(loaded.Errors);
        Assert.Equal($"설정 오류: 설정 파일을 읽을 수 없습니다: {overridePath}", message);
        Assert.DoesNotContain("secret-x", message, StringComparison.Ordinal);
    }
}
