using System.Text.Json;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.InstallSetup;

/// <summary>
/// 이전 입력값 읽기·저장과 서비스 환경 값 단계(INS-003 BR-39~BR-48). 기대하는 계약:
/// <c>SetupPorts</c>에 <c>Settings</c>(<c>IInstallSettingsStore</c>)와 <c>ServiceEnvironment</c>(<c>IServiceEnvironment</c>)가 더해진다.
/// </summary>
public sealed class UpgradeSetupRunTests
{
    private readonly MemorySetupFiles _files = new();
    private readonly FakeSetupOffsets _offsets = new();
    private readonly FakeInstallSettings _settings = new();
    private readonly FakeServiceEnvironment _environment = new();

    private Task<SetupOutcome> Run(IReadOnlyList<string> arguments)
    {
        var ports = new SetupPorts
        {
            Files = _files,
            Security = new FakeSetupSecurity(),
            Protector = new FakeMachineProtector(),
            Offsets = _offsets,
            Settings = _settings,
            ServiceEnvironment = _environment,
        };
        return new SetupRunner(SetupSamples.FakePaths, ports, new ManualTimeProvider()).RunAsync(arguments, CancellationToken.None);
    }

    private static IEnumerable<string> StepNames(SetupOutcome outcome) => outcome.Lines
        .Where(line => line.StartsWith("완료: ", StringComparison.Ordinal)
            || line.StartsWith("경고: ", StringComparison.Ordinal)
            || line.StartsWith("실패: ", StringComparison.Ordinal))
        .Select(line => line[4..].Split(" (")[0]);

    private JsonElement OverrideAgent() =>
        JsonDocument.Parse(_files.Files[SetupSamples.InstallPath("appsettings.override.json")]).RootElement.GetProperty("Agent").Clone();

    // Scenario: INS-003/S-04 레지스트리를 읽지 못해도 속성과 기본값으로 설치를 계속한다
    [Fact]
    [Trait("Scenario", "INS-003/S-04")]
    public async Task Run_RegistryUnreadable_ContinuesWithPropertiesAndDefaults()
    {
        // Given
        _settings.ReadFailure = new UnauthorizedAccessException("거부");
        // When
        var outcome = await Run(SetupSamples.NoProfile("PROTECTION_MODE=Rpc"));
        // Then
        var lines = outcome.Lines.ToList();
        Assert.Equal("경고: 이전 입력값 (UnauthorizedAccessException)", lines[lines.IndexOf("완료: 데이터 폴더") + 1]);
        Assert.DoesNotContain(lines, line => line.StartsWith("완료: 이전 입력값", StringComparison.Ordinal));
        Assert.Equal("Rpc", OverrideAgent().GetProperty("ProtectionMode").GetString());
        Assert.Equal(["PURPLEX_PROFILE=Production"], Assert.Single(_environment.Writes));
        Assert.Equal(0, outcome.ExitCode);
    }

    // Scenario: INS-003/S-06 저장은 표준 표기로 쓰고 기본값에서 온 이름은 지우며 다른 이름은 건드리지 않는다
    [Fact]
    [Trait("Scenario", "INS-003/S-06")]
    public async Task Run_Success_SavesCanonicalValuesAndLeavesOtherNames()
    {
        // Given
        _settings.Values["AGENT_ID"] = "dc01";
        _settings.Values["OTHER"] = "keep";
        // When
        var outcome = await Run(SetupSamples.NoProfile("PROTECTION_MODE=ldap", "USE_TLS=true", "GRPC_TLS=False", "AGENT_ID=dc02"));
        // Then
        Assert.Equal(
            ["AGENT_ID=dc02", "GRPC_TLS=0", "OTHER=keep", "PROTECTION_MODE=Ldap", "USE_TLS=1"],
            _settings.Values.Select(pair => $"{pair.Key}={pair.Value}").Order(StringComparer.Ordinal));
        Assert.Contains("완료: 설치 입력값 저장", outcome.Lines);
    }

    // Scenario: INS-003/S-07 단계는 BR-48 순서이고 서비스 환경 값이 실패하면 종료 코드 3으로 멈춘다
    [Theory]
    [Trait("Scenario", "INS-003/S-07")]
    [InlineData(false, "데이터 폴더,이전 입력값,설정 덮어쓰기 파일,포털 토큰,빈 규칙 파일,인증서 폴더,서비스 환경 값,설치 입력값 저장,심볼 캐시 폴더,함수 주소 계산", 0)]
    [InlineData(true, "데이터 폴더,이전 입력값,설정 덮어쓰기 파일,포털 토큰,빈 규칙 파일,인증서 폴더,서비스 환경 값", 3)]
    public async Task Run_StepOrder_StopsAtFailedServiceEnvironment(bool environmentFails, string steps, int code)
    {
        // Given
        _environment.Failure = environmentFails ? new IOException("키 없음") : null;
        // 함수 주소 계산이 성공하면 단계 이름 줄이 없으므로, 경고 줄이 나오게 실패를 돌려준다.
        _offsets.Returns(["offsets-error: 심볼을 찾을 수 없습니다"], 1);
        // When
        var outcome = await Run(SetupSamples.NoProfile("RUN_OFFSET_EXTRACTION=1"));
        // Then
        Assert.Equal(steps.Split(','), StepNames(outcome));
        Assert.Equal(environmentFails, outcome.Lines.Any(line => line.StartsWith("실패: 서비스 환경 값 (", StringComparison.Ordinal)));
        Assert.Equal(code, outcome.ExitCode);
        Assert.Equal($"종료 코드 {code}", outcome.Lines[^1]);
    }

    // Scenario: INS-003/S-08 설치 입력값 저장이 실패해도 경고만 남기고 종료 코드 0이다
    [Fact]
    [Trait("Scenario", "INS-003/S-08")]
    public async Task Run_SavingInputsFails_WarnsAndContinues()
    {
        // Given
        _settings.WriteFailure = new UnauthorizedAccessException("거부");
        // When
        var outcome = await Run(SetupSamples.NoProfile());
        // Then
        var lines = outcome.Lines.ToList();
        var warning = lines.IndexOf("경고: 설치 입력값 저장 (UnauthorizedAccessException)");
        Assert.True(warning >= 0);
        Assert.True(lines.IndexOf("완료: 심볼 캐시 폴더") > warning);
        Assert.Equal(0, outcome.ExitCode);
    }

    // Scenario: INS-003/S-09 서비스 환경 값은 합친 프로필 하나만 담는다
    [Theory]
    [Trait("Scenario", "INS-003/S-09")]
    [InlineData("", "Dev", "Dev")]
    [InlineData("", null, "Production")]
    [InlineData("local", "Dev", "Local")]
    public async Task Run_ServiceEnvironment_HoldsOnlyTheMergedProfile(string property, string? registry, string expected)
    {
        // Given
        if (registry is not null)
        {
            _settings.Values["AGENT_PROFILE"] = registry;
        }

        // When
        await Run(SetupSamples.NoProfile("AGENT_PROFILE=" + property));
        // Then
        Assert.Equal(["PURPLEX_PROFILE=" + expected], Assert.Single(_environment.Writes));
    }
}
