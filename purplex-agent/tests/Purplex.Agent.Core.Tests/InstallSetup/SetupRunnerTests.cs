using System.Text;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.InstallSetup;

/// <summary>
/// setup 단계 실행과 기록(INS-002 BR-25~BR-29, BR-35~BR-44). 기대하는 계약:
/// <c>new SetupRunner(paths, ports, timeProvider).RunAsync(arguments, token)</c>이 <c>SetupOutcome</c>(ExitCode, Lines, ErrorLines)을 돌려준다.
/// Lines는 기록 파일과 표준 출력에 쓰는 줄이고 마지막 줄은 늘 "종료 코드 n"이다.
/// </summary>
public sealed class SetupRunnerTests
{
    private static readonly string Log = SetupSamples.DataPath("install-setup.log");
    private static readonly string Symbols = SetupSamples.FakePaths.SymbolCacheDirectory;
    private static readonly string Data = SetupSamples.FakePaths.ProgramDataDirectory;

    private readonly MemorySetupFiles _files = new();
    private readonly FakeSetupSecurity _security = new();
    private readonly FakeMachineProtector _protector = new();
    private readonly FakeSetupOffsets _offsets = new();
    private readonly FakeInstallSettings _settings = new();
    private readonly FakeServiceEnvironment _environment = new();
    private readonly ManualTimeProvider _clock = new();

    private SetupRunner NewRunner() => new(
        SetupSamples.FakePaths,
        new SetupPorts { Files = _files, Security = _security, Protector = _protector, Offsets = _offsets, Settings = _settings, ServiceEnvironment = _environment },
        _clock);

    private Task<SetupOutcome> Run(IReadOnlyList<string> arguments) => NewRunner().RunAsync(arguments, CancellationToken.None);

    private static IEnumerable<string> RanSteps(SetupOutcome outcome) => outcome.Lines
        .Where(line => line.StartsWith("완료: ", StringComparison.Ordinal) || line.StartsWith("실패: ", StringComparison.Ordinal))
        .Select(line => line[4..].Split(" (")[0]);

    // Scenario: INS-002/S-11 필수 단계가 실패하면 종료 코드 3이고 뒤 단계를 실행하지 않는다
    [Theory]
    [Trait("Scenario", "INS-002/S-11")]
    [InlineData("설정 덮어쓰기 파일", "데이터 폴더,이전 입력값,설정 덮어쓰기 파일", "디스크 오류")]
    [InlineData("포털 토큰", "데이터 폴더,이전 입력값,설정 덮어쓰기 파일,포털 토큰", "IOException")]
    [InlineData("빈 규칙 파일", "데이터 폴더,이전 입력값,설정 덮어쓰기 파일,포털 토큰,빈 규칙 파일", "디스크 오류")]
    [InlineData("인증서 폴더", "데이터 폴더,이전 입력값,설정 덮어쓰기 파일,포털 토큰,빈 규칙 파일,인증서 폴더", "디스크 오류")]
    public async Task Run_RequiredStepFails_StopsWithCodeThreeAndSkipsLaterSteps(string step, string ran, string reason)
    {
        // Given
        var failing = step switch
        {
            "설정 덮어쓰기 파일" => SetupSamples.InstallPath("appsettings.override.json"),
            "포털 토큰" => SetupSamples.DataPath(".portal-token"),
            "빈 규칙 파일" => SetupSamples.DataPath(@"rules\ldap-rules.json"),
            _ => SetupSamples.DataPath("certs"),
        };
        _files.FailOn(failing, "디스크 오류");
        // When
        var outcome = await Run(SetupSamples.With("PORTAL_TOKEN=" + SetupSamples.Token));
        // Then
        Assert.Equal(ran.Split(','), RanSteps(outcome));
        Assert.Contains($"실패: {step} ({reason})", outcome.Lines);
        Assert.Equal("종료 코드 3", outcome.Lines[^1]);
        Assert.Equal(3, outcome.ExitCode);
        Assert.Empty(_security.RequestsFor(Symbols));
    }

    // Scenario: INS-002/S-12 심볼 캐시 폴더는 상태에 따라 만들거나 권한을 맞추거나 경고만 남긴다
    [Theory]
    [Trait("Scenario", "INS-002/S-12")]
    [InlineData("없음", true, "완료: 심볼 캐시 폴더")]
    [InlineData("보통 폴더", false, "완료: 심볼 캐시 폴더")]
    [InlineData("파일", null, "경고: 심볼 캐시 폴더 (파일입니다)")]
    [InlineData("연결 지점", null, "경고: 심볼 캐시 폴더 (연결 지점입니다)")]
    [InlineData("권한 거부", false, "경고: 심볼 캐시 폴더 (접근 거부)")]
    public async Task Run_SymbolCacheState_DecidesAclRequestAndLine(string state, bool? createsFolder, string line)
    {
        // Given
        switch (state)
        {
            case "보통 폴더" or "권한 거부":
                _security.SetState(Symbols, SetupFolderKind.Directory, SetupOwner.Other);
                break;
            case "파일":
                _security.SetState(Symbols, SetupFolderKind.File);
                break;
            case "연결 지점":
                _security.SetState(Symbols, SetupFolderKind.ReparsePoint);
                break;
        }

        if (state == "권한 거부")
        {
            _security.FailApply(Symbols, "접근 거부");
        }

        // When
        var outcome = await Run(SetupSamples.Defaults());
        // Then
        var requests = _security.RequestsFor(Symbols).ToList();
        Assert.Equal(createsFolder is null ? 0 : 1, requests.Count);
        if (createsFolder is { } create)
        {
            Assert.Equal(create, requests[0].CreateFolder);
            Assert.True(requests[0].Protected);
            Assert.Equal([SetupAccount.System, SetupAccount.Administrators], requests[0].FullControl);
            Assert.True(requests[0].InheritToChildren);
            Assert.Equal(SetupAccount.Administrators, requests[0].Owner);
        }

        Assert.Contains(line, outcome.Lines);
        Assert.Equal(0, outcome.ExitCode);
        Assert.DoesNotContain(_files.Files.Keys, path => path.StartsWith(Symbols, StringComparison.OrdinalIgnoreCase));
    }

    // Scenario: INS-002/S-13 데이터 폴더는 연결 지점이거나 소유자가 낯설면 실패한다
    [Theory]
    [Trait("Scenario", "INS-002/S-13")]
    [InlineData("없음", true, "완료: 데이터 폴더", 0)]
    [InlineData("소유자 SYSTEM", false, "완료: 데이터 폴더", 0)]
    [InlineData("소유자 Administrators", false, "완료: 데이터 폴더", 0)]
    [InlineData("연결 지점", null, "실패: 데이터 폴더 (연결 지점입니다)", 3)]
    [InlineData("소유자 일반 사용자", null, "실패: 데이터 폴더 (소유자가 SYSTEM이나 Administrators가 아닙니다)", 3)]
    public async Task Run_DataFolderState_DecidesAclRequestLineAndExitCode(string state, bool? createsFolder, string line, int code)
    {
        // Given
        switch (state)
        {
            case "소유자 SYSTEM":
                _security.SetState(Data, SetupFolderKind.Directory, SetupOwner.System);
                break;
            case "소유자 Administrators":
                _security.SetState(Data, SetupFolderKind.Directory, SetupOwner.Administrators);
                break;
            case "연결 지점":
                _security.SetState(Data, SetupFolderKind.ReparsePoint);
                break;
            case "소유자 일반 사용자":
                _security.SetState(Data, SetupFolderKind.Directory, SetupOwner.Other);
                break;
        }

        // When
        var outcome = await Run(SetupSamples.Defaults());
        // Then
        var requests = _security.RequestsFor(Data).ToList();
        Assert.Equal(createsFolder is null ? 0 : 1, requests.Count);
        if (createsFolder is { } create)
        {
            Assert.Equal(create, requests[0].CreateFolder);
            Assert.True(requests[0].Protected);
            Assert.Equal([SetupAccount.System, SetupAccount.Administrators], requests[0].FullControl);
            Assert.True(requests[0].InheritToChildren);
            Assert.Equal(SetupAccount.Administrators, requests[0].Owner);
        }

        Assert.Contains(line, outcome.Lines);
        Assert.Equal(code, outcome.ExitCode);
        Assert.Equal(code == 0, _files.Files.ContainsKey(Log));
    }

    // Scenario: INS-002/S-14 함수 주소 계산은 켤 때만 돌고 결과가 종료 코드를 바꾸지 않는다
    [Theory]
    [Trait("Scenario", "INS-002/S-14")]
    [InlineData("0", "성공", 0)]
    [InlineData("1", "성공", 1)]
    [InlineData("1", "오류", 1)]
    [InlineData("1", "멈춤", 1)]
    public async Task Run_OffsetExtraction_RunsOnlyWhenEnabledAndNeverChangesExitCode(string flag, string result, int calls)
    {
        // Given
        var expectedLines = new List<string> { "offsets: file=C:\\Windows\\System32\\ntdsai.dll export=3 symbol=5" };
        expectedLines.AddRange(Enumerable.Range(1, 16).Select(number => $"Key{number}={number * 16}"));
        switch (result)
        {
            case "성공":
                _offsets.Returns(expectedLines, 0);
                break;
            case "오류":
                _offsets.Returns(["offsets-error: 심볼을 찾을 수 없습니다"], 1);
                break;
            default:
                _offsets.NeverCompletes();
                break;
        }

        var arguments = SetupSamples.With("RUN_OFFSET_EXTRACTION=" + flag);
        // When
        var outcome = await RunAdvancingPastLimit(arguments, result == "멈춤");
        // Then
        Assert.Equal(calls, _offsets.Calls);
        Assert.Equal(0, outcome.ExitCode);
        var offsetLines = outcome.Lines.Where(line => line.Contains("함수 주소 계산", StringComparison.Ordinal)).ToList();
        Assert.Equal(flag == "0" || result == "성공" ? 0 : 1, offsetLines.Count);
        AssertOffsetLines(outcome, flag, result, expectedLines);
    }

    private static void AssertOffsetLines(SetupOutcome outcome, string flag, string result, List<string> expectedLines)
    {
        if (flag == "1" && result == "성공")
        {
            var start = outcome.Lines.ToList().IndexOf(expectedLines[0]);
            Assert.True(start >= 0);
            Assert.Equal(expectedLines, outcome.Lines.Skip(start).Take(17));
        }

        if (result == "오류")
        {
            Assert.Contains("경고: 함수 주소 계산 (심볼을 찾을 수 없습니다)", outcome.Lines);
        }

        if (result == "멈춤")
        {
            Assert.Contains("경고: 함수 주소 계산 (120초 안에 끝나지 않았습니다)", outcome.Lines);
        }
    }

    private async Task<SetupOutcome> RunAdvancingPastLimit(IReadOnlyList<string> arguments, bool hangs)
    {
        var running = Run(arguments);
        if (hangs)
        {
            SpinWait.SpinUntil(() => _clock.HasTimerDueIn(TimeSpan.FromSeconds(120)), TimeSpan.FromSeconds(5));
            _clock.Advance(TimeSpan.FromSeconds(120));
        }

        return await running.WaitAsync(TimeSpan.FromSeconds(30));
    }

    // Scenario: INS-002/S-15 성공한 실행의 기록은 단계 순서대로 한 줄씩이고 마지막 줄은 종료 코드다
    [Fact]
    [Trait("Scenario", "INS-002/S-15")]
    public async Task Run_Success_RecordsOneLinePerStepEndingWithExitCode()
    {
        // Given
        var arguments = SetupSamples.With("PORTAL_TOKEN=" + SetupSamples.Token);
        // When
        var outcome = await Run(arguments);
        // Then
        string[] expected =
        [
            "완료: 데이터 폴더", "완료: 이전 입력값 (가져온 값 0개)", "완료: 설정 덮어쓰기 파일", "완료: 포털 토큰", "완료: 빈 규칙 파일 (만든 파일 2개)",
            "완료: 인증서 폴더", "완료: 서비스 환경 값", "완료: 설치 입력값 저장", "완료: 심볼 캐시 폴더", "종료 코드 0",
        ];
        Assert.Equal(expected, outcome.Lines);
        Assert.Equal(expected, _files.TextOf(Log).TrimEnd('\r', '\n').Split(["\r\n", "\n"], StringSplitOptions.None));
        Assert.NotEqual(0xEF, _files.Files[Log][0]);
        Assert.Empty(outcome.ErrorLines);
    }

    // Scenario: INS-002/S-16 토큰을 주지 않으면 토큰 파일을 건드리지 않고 경고만 남긴다
    [Fact]
    [Trait("Scenario", "INS-002/S-16")]
    public async Task Run_WithoutToken_LeavesTokenFileAloneAndWarns()
    {
        // Given
        var arguments = SetupSamples.Defaults();
        // When
        var outcome = await Run(arguments);
        // Then
        Assert.Empty(_protector.Calls);
        Assert.DoesNotContain(_files.Files.Keys, path => path.EndsWith(".portal-token", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(_files.ProtectedWrites);
        Assert.Contains("경고: 포털 토큰 (속성이 비어 있어 기존 파일을 그대로 둡니다)", outcome.Lines);
        Assert.Equal(0, outcome.ExitCode);
        Assert.Contains("종료 코드 0", Encoding.UTF8.GetString(_files.Files[Log]), StringComparison.Ordinal);
    }
}
