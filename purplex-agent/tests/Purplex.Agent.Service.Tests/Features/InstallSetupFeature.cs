using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Commands;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.InstallSetup;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 설치 프로그램은 setup 한 번으로 서비스가 처음 시작할 준비를 마친다(INS-002 4장).
/// 대체: DPAPI, 권한 걸기, 함수 주소 계산, 설치 입력값 레지스트리, 서비스 환경 값(가짜). 파일은 임시 폴더의 실제 파일이고 purplex-rules.dll도 실제다.
/// </summary>
public sealed class InstallSetupFeature : IDisposable
{
    private readonly InstallSetupRig _rig = new();
    private static readonly string[] SetupVerb = ["setup"];
    private static readonly string[] SetupVerbCapitalized = ["Setup"];

    public void Dispose() => _rig.Dispose();

    private static List<string> WithToken(string token, params string[] replacements) =>
        SetupSamples.With([.. replacements, "PORTAL_TOKEN=" + token]);

    private JsonElement OverrideAgent() => JsonDocument.Parse(File.ReadAllBytes(_rig.OverridePath)).RootElement.GetProperty("Agent").Clone();

    // Scenario: INS-002/S-17 만든 설정 덮어쓰기 파일을 에이전트가 오류 없이 같은 값으로 읽는다
    [Fact]
    [Trait("Scenario", "INS-002/S-17")]
    public async Task Setup_WritesOverrideFile_AgentReadsItWithoutErrors()
    {
        // Given
        DeployedSettings.CopyAllTo(_rig.Install);
        var arguments = SetupSamples.With(
            "SERVER_PORTAL_URL=https://portal.example:8443", "PROTECTION_MODE=Rpc", "AGENT_ID=dc01", "USE_TLS=false", "GRPC_TLS=true");
        // When
        var exitCode = await _rig.RunSetupAsync(arguments);
        // Then
        Assert.Equal(0, exitCode);
        Assert.True(File.Exists(_rig.OverridePath));
        var expectedNames = DeployedSettings.FileNames.Append("appsettings.override.json").OrderBy(name => name, StringComparer.Ordinal);
        var actualNames = Directory.GetFiles(_rig.Install).Select(path => Path.GetFileName(path)).OrderBy(name => name, StringComparer.Ordinal);
        Assert.Equal(expectedNames, actualNames);
        var loaded = SettingsLoader.Load(_rig.Environment, []);
        Assert.Empty(loaded.Errors);
        var settings = loaded.Settings!;
        Assert.Equal("https://portal.example:8443", settings.ServerPortalUrl);
        Assert.Equal(ProtectionMode.Rpc, settings.ProtectionMode);
        Assert.Equal("dc01", settings.AgentId);
        Assert.False(settings.PortalTls);
        Assert.True(settings.GrpcTls);
        Assert.Equal(Path.Combine(_rig.Data, "certs", "client.crt"), settings.GrpcTlsCertPath);
    }

    // Scenario: INS-002/S-18 빈 규칙 파일은 없는 것만 만들고 있던 파일은 바이트가 그대로다
    [Fact]
    [Trait("Scenario", "INS-002/S-18")]
    public async Task Setup_ExistingRuleFiles_AreKeptByteForByteAndMissingOneIsCreatedEmpty()
    {
        // Given
        var rules = Path.Combine(_rig.Data, "rules");
        Directory.CreateDirectory(rules);
        byte[] operatorRules = [0x7B, 0x22, 0xEC, 0x9A, 0xB4, 0x22, 0x7D, 0x00, 0xFF];
        byte[] operatorBackup = [0x01, 0x02, 0x03, 0xFE];
        File.WriteAllBytes(Path.Combine(rules, "rpc-rules.json"), operatorRules);
        File.WriteAllBytes(Path.Combine(rules, "rpc-rules.json.bak"), operatorBackup);
        // When
        var exitCode = await _rig.RunSetupAsync(SetupSamples.Defaults());
        // Then
        Assert.Equal(0, exitCode);
        var ldapPath = Path.Combine(rules, "ldap-rules.json");
        using var validator = AgentHarness.WithRulesLibrary();
        Assert.Equal(0, await validator.RunAsync("validate", ldapPath));
        Assert.Equal($"통과: {ldapPath}", validator.Captured.OutputLines[0]);
        Assert.Equal(0, JsonDocument.Parse(File.ReadAllBytes(ldapPath)).RootElement.GetProperty("rules").GetArrayLength());
        Assert.Equal(operatorRules, File.ReadAllBytes(Path.Combine(rules, "rpc-rules.json")));
        Assert.Equal(operatorBackup, File.ReadAllBytes(Path.Combine(rules, "rpc-rules.json.bak")));
        Assert.False(File.Exists(Path.Combine(rules, "rpc-platform-filters.json")));
        Assert.Contains("완료: 빈 규칙 파일 (만든 파일 1개)", _rig.LogLines());
    }

    // Scenario: INS-002/S-19 토큰은 정해진 엔트로피로 암호화되어 관리자 전용 숨김 파일이 되고 어디에도 새지 않는다
    [Fact]
    [Trait("Scenario", "INS-002/S-19")]
    public async Task Setup_Token_IsEncryptedWithAgreedEntropyStoredHiddenAndNeverLeaks()
    {
        // Given
        var arguments = SetupSamples.With("PORTAL_TOKEN= " + SetupSamples.Token + " ");
        // When
        var exitCode = await _rig.RunSetupAsync(arguments);
        // Then
        Assert.Equal(0, exitCode);
        var call = Assert.Single(_rig.Protector.Calls);
        Assert.Equal(Encoding.UTF8.GetBytes(SetupSamples.Token), call.Data);
        Assert.Equal(Encoding.UTF8.GetBytes("Purplex.Agent.PortalToken.v1"), call.Entropy);
        Assert.Equal(SetupProtectionScope.LocalMachine, call.Scope);
        var tokenPath = Path.Combine(_rig.Data, ".portal-token");
        Assert.Equal(FakeMachineProtector.ResultOfCall(1), File.ReadAllBytes(tokenPath));
        Assert.True(File.GetAttributes(tokenPath).HasFlag(FileAttributes.Hidden));
        var tokenCalls = _rig.Security.Calls.Where(c => c.Request.Path.StartsWith(tokenPath, StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.NotEmpty(tokenCalls);
        Assert.All(tokenCalls, c =>
        {
            Assert.Equal(0, c.LengthAtRequest);
            Assert.True(c.Request.Protected);
            Assert.Equal([SetupAccount.System, SetupAccount.Administrators], c.Request.FullControl);
        });
        Assert.DoesNotContain(SetupSamples.Token, _rig.Harness.Captured.OutputText, StringComparison.Ordinal);
        Assert.DoesNotContain(SetupSamples.Token, _rig.Harness.Captured.ErrorText, StringComparison.Ordinal);
        Assert.DoesNotContain(SetupSamples.Token, File.ReadAllText(_rig.LogPath), StringComparison.Ordinal);
        Assert.DoesNotContain(SetupSamples.Token, File.ReadAllText(_rig.OverridePath), StringComparison.Ordinal);
    }

    // Scenario: INS-002/S-20 다시 설치하면 설정과 토큰은 새 값으로 바뀌고 규칙 파일은 그대로다
    [Fact]
    [Trait("Scenario", "INS-002/S-20")]
    public async Task Setup_RunAgain_ReplacesSettingsAndTokenButKeepsRuleFiles()
    {
        // Given
        await _rig.RunSetupAsync(WithToken(SetupSamples.Token, "PROTECTION_MODE=Ldap"));
        var ldapRules = Path.Combine(_rig.Data, "rules", "ldap-rules.json");
        byte[] operatorRules = [0x7B, 0x22, 0x72, 0x22, 0x7D, 0x0A];
        File.WriteAllBytes(ldapRules, operatorRules);
        // When
        var exitCode = await _rig.RunSetupAsync(WithToken("tok-INS002-new", "PROTECTION_MODE=Both"));
        // Then
        Assert.Equal(0, exitCode);
        Assert.Equal("Both", OverrideAgent().GetProperty("ProtectionMode").GetString());
        Assert.Equal(Encoding.UTF8.GetBytes("tok-INS002-new"), _rig.Protector.Calls[1].Data);
        Assert.Equal(FakeMachineProtector.ResultOfCall(2), File.ReadAllBytes(Path.Combine(_rig.Data, ".portal-token")));
        Assert.Equal(operatorRules, File.ReadAllBytes(ldapRules));
        Assert.Contains("완료: 빈 규칙 파일 (만든 파일 0개)", _rig.LogLines());
    }

    // Scenario: INS-002/S-21 속성이 틀리면 데이터 폴더와 기록 말고는 아무것도 만들지 않는다
    [Fact]
    [Trait("Scenario", "INS-002/S-21")]
    public async Task Setup_InvalidProperty_CreatesOnlyDataFolderAndLog()
    {
        // Given
        var arguments = WithToken(SetupSamples.Token, "PROTECTION_MODE=ldpa");
        // When
        var exitCode = await _rig.RunSetupAsync(arguments);
        // Then
        Assert.Equal(1, exitCode);
        Assert.False(File.Exists(_rig.OverridePath));
        Assert.Equal(["install-setup.log"], Directory.GetFileSystemEntries(_rig.Data).Select(path => Path.GetFileName(path)).ToArray());
        Assert.Equal(
            [
                "완료: 데이터 폴더",
                "완료: 이전 입력값 (가져온 값 0개)",
                "설정 오류: PROTECTION_MODE 값 'ldpa'이(가) 올바르지 않습니다 (허용: Ldap, Rpc, Both)",
                "종료 코드 1",
            ],
            _rig.LogLines());
        Assert.Empty(_rig.Security.RequestsFor(_rig.Symbols));
    }

    // Scenario: INS-002/S-22 setup은 명령으로 해석되지만 도움말에는 없고, 다른 명령의 해석은 그대로다
    [Fact]
    [Trait("Scenario", "INS-002/S-22")]
    public async Task Setup_WithDefaultBundle_IsInterpretedAsSetupAndExitsZero()
    {
        // Given
        var commandLine = SetupVerb.Concat(SetupSamples.Defaults()).ToArray();
        // When
        var exitCode = await _rig.RunAsync(commandLine);
        // Then
        Assert.Equal(ExecutionKind.Setup, CommandLineInterpreter.Interpret(commandLine).Kind);
        Assert.Equal(0, exitCode);
    }

    // Scenario: INS-002/S-22 setup은 명령으로 해석되지만 도움말에는 없고, 다른 명령의 해석은 그대로다
    [Fact]
    [Trait("Scenario", "INS-002/S-22")]
    public async Task Setup_WithoutArguments_WritesOneUsageLineAndExitsTwo()
    {
        // Given
        // When
        var exitCode = await _rig.RunAsync(["setup"]);
        // Then
        Assert.Equal(2, exitCode);
        Assert.Equal(["setup 인수가 없습니다: SERVER_PORTAL_URL"], _rig.Harness.Captured.ErrorLines);
    }

    // Scenario: INS-002/S-22 setup은 명령으로 해석되지만 도움말에는 없고, 다른 명령의 해석은 그대로다
    [Theory]
    [Trait("Scenario", "INS-002/S-22")]
    [InlineData("TLS_CERT_DIR=D:\\certs\" RUN_OFFSET_EXTRACTION=0 PORTAL_TOKEN=", 7)]
    [InlineData("COLLECTOR_URL=x PORTAL_TOKEN=", 10)]
    [InlineData("VERBOSE PORTAL_TOKEN=", 10)]
    public async Task Setup_MalformedArgumentHoldingToken_ExitsTwoAndLeaksNothing(string prefix, int position)
    {
        // Given
        var arguments = SetupSamples.Defaults().Take(position - 1).Append(prefix + SetupSamples.Token).ToList();
        // When
        var exitCode = await _rig.RunSetupAsync(arguments);
        // Then
        Assert.Equal(2, exitCode);
        Assert.Equal([$"사용 오류: {position}번째 인수의 형식이 올바르지 않습니다"], _rig.Harness.Captured.ErrorLines);
        Assert.DoesNotContain(SetupSamples.Token, _rig.Harness.Captured.OutputText, StringComparison.Ordinal);
        Assert.DoesNotContain(SetupSamples.Token, _rig.Harness.Captured.ErrorText, StringComparison.Ordinal);
        if (File.Exists(_rig.LogPath))
        {
            Assert.DoesNotContain(SetupSamples.Token, File.ReadAllText(_rig.LogPath), StringComparison.Ordinal);
        }
    }

    // Scenario: INS-002/S-22 setup은 명령으로 해석되지만 도움말에는 없고, 다른 명령의 해석은 그대로다
    [Fact]
    [Trait("Scenario", "INS-002/S-22")]
    public async Task Help_DoesNotMentionSetup()
    {
        // Given
        // When
        var exitCode = await _rig.RunAsync(["--help"]);
        // Then
        Assert.Equal(0, exitCode);
        Assert.NotEmpty(_rig.Harness.Captured.OutputLines);
        Assert.DoesNotContain(_rig.Harness.Captured.OutputLines, line => line.Contains("setup", StringComparison.Ordinal));
    }

    // Scenario: INS-002/S-22 setup은 명령으로 해석되지만 도움말에는 없고, 다른 명령의 해석은 그대로다
    [Fact]
    [Trait("Scenario", "INS-002/S-22")]
    public void Interpret_SettingArgumentAndStatus_KeepTheirPreviousMeaning()
    {
        // Given
        // When
        var host = CommandLineInterpreter.Interpret(["--Agent:LogLevel=Debug"]);
        var status = CommandLineInterpreter.Interpret(["status"]);
        // Then
        Assert.Equal(ExecutionKind.Host, host.Kind);
        Assert.Equal(ExecutionKind.Status, status.Kind);
    }

    // Scenario: INS-002/S-22 setup은 명령으로 해석되지만 도움말에는 없고, 다른 명령의 해석은 그대로다
    [Fact]
    [Trait("Scenario", "INS-002/S-22")]
    public async Task Setup_WithCapitalS_IsAnUnknownCommand()
    {
        // Given
        var commandLine = SetupVerbCapitalized.Concat(SetupSamples.Defaults()).ToArray();
        // When
        var exitCode = await _rig.RunAsync(commandLine);
        // Then
        Assert.Equal(2, exitCode);
        Assert.Equal("알 수 없는 명령입니다: Setup", _rig.Harness.Captured.ErrorLines[0]);
        Assert.False(File.Exists(_rig.OverridePath));
    }

    // Scenario: INS-003/S-30 업그레이드처럼 속성 없이 setup을 돌려도 이전 설정이 이어진다
    [Fact]
    [Trait("Scenario", "INS-003/S-30")]
    public async Task Setup_UpgradeWithoutProperties_KeepsPreviousSettings()
    {
        // Given
        DeployedSettings.CopyAllTo(_rig.Install);
        _rig.Settings.Values["SERVER_PORTAL_URL"] = "https://p1.example";
        _rig.Settings.Values["PROTECTION_MODE"] = "Ldap";
        _rig.Settings.Values["AGENT_PROFILE"] = "Dev";
        // When
        var exitCode = await _rig.RunSetupAsync(SetupSamples.NoProfile("PROTECTION_MODE=Both"));
        // Then
        var settings = SettingsLoader.Load(_rig.Environment, []).Settings!;
        Assert.Equal("https://p1.example", settings.ServerPortalUrl);
        Assert.Equal(ProtectionMode.Both, settings.ProtectionMode);
        Assert.Equal(["PURPLEX_PROFILE=Dev"], Assert.Single(_rig.ServiceEnvironment.Writes));
        Assert.Equal(
            ["AGENT_PROFILE=Dev", "PROTECTION_MODE=Both", "SERVER_PORTAL_URL=https://p1.example"],
            _rig.Settings.Values.Select(pair => $"{pair.Key}={pair.Value}").Order(StringComparer.Ordinal));
        Assert.Equal(0, exitCode);
    }

    // Scenario: INS-002/S-23 설정 덮어쓰기 파일을 쓰지 못하면 종료 코드 3이고 뒤 단계를 하지 않는다
    [Fact]
    [Trait("Scenario", "INS-002/S-23")]
    public async Task Setup_OverrideFileWriteDenied_ExitsThreeAndSkipsLaterSteps()
    {
        // Given
        _rig.FilesFactory = () => new FailingSetupFiles(new SetupFileSystem(_rig.Security), _rig.Install, "접근이 거부되었습니다");
        // When
        var exitCode = await _rig.RunSetupAsync(WithToken(SetupSamples.Token));
        // Then
        Assert.Equal(3, exitCode);
        var lines = _rig.LogLines();
        Assert.Contains("실패: 설정 덮어쓰기 파일 (접근이 거부되었습니다)", lines);
        Assert.Equal("종료 코드 3", lines[^1]);
        Assert.False(File.Exists(Path.Combine(_rig.Data, ".portal-token")));
        Assert.False(Directory.Exists(Path.Combine(_rig.Data, "rules")));
    }
}
