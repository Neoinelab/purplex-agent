using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Uninstall;

namespace Purplex.Agent.Core.Tests.InstallSetup;

/// <summary>
/// 정리 명령의 단계 순서, 경고, 종료 코드, 제거 기록(INS-003 BR-14~BR-21, BR-27, BR-36, BR-37). 기대하는 계약:
/// <c>new UninstallRunner(paths, ports, timeProvider).RunAsync(arguments, token)</c>이 <c>UninstallOutcome</c>(ExitCode, Lines, ErrorLines)을 돌려주고,
/// Lines는 표준 출력에 쓰는 줄이며 마지막 줄은 "종료 코드 n"이다.
/// </summary>
public sealed class UninstallCleanupTests : IDisposable
{
    private static readonly string[] AllSteps =
    [
        "서비스 멈춤 확인", "제거 표시 파일", "LDAP DLL 빼기", "Windows 필터 지우기",
        "포털 토큰 지우기", "데이터 정리", "설치 입력값 지우기", "이벤트 로그 원본 지우기",
    ];

    private readonly UninstallRig _rig = new();

    public void Dispose() => _rig.Dispose();

    private static IEnumerable<string> StepNames(UninstallOutcome outcome) => outcome.Lines
        .Where(line => line.StartsWith("완료: ", StringComparison.Ordinal) || line.StartsWith("경고: ", StringComparison.Ordinal))
        .Select(line => line[4..].Split(" (")[0]);

    // Scenario: INS-003/S-12 단계는 여덟 개 순서대로 돌고 경고가 있으면 종료 코드 1이다
    [Theory]
    [Trait("Scenario", "INS-003/S-12")]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public async Task Cleanup_AllPortsSucceed_RunsEightStepsInOrder(bool markerExists, int code)
    {
        // Given
        if (markerExists)
        {
            _rig.WriteData("uninstall-pending.flag", string.Empty);
        }

        // When
        var outcome = await _rig.CleanupAsync();
        // Then
        Assert.Equal(AllSteps, StepNames(outcome));
        Assert.Equal(
            markerExists ? "완료: 제거 표시 파일" : "경고: 제거 표시 파일 (없습니다. 포털에 unregister가 가지 않았을 수 있습니다)",
            outcome.Lines[1]);
        Assert.Equal(code, outcome.ExitCode);
        Assert.Equal($"종료 코드 {code}", outcome.Lines[^1]);
    }

    // Scenario: INS-003/S-13 서비스가 30초 안에 멈추지 않으면 데이터 정리만 건너뛴다
    [Fact]
    [Trait("Scenario", "INS-003/S-13")]
    public async Task Cleanup_ServiceNeverStops_SkipsOnlyDataCleanup()
    {
        // Given
        _rig.Service.State = AgentServiceState.Active;
        _rig.WriteData(".portal-token");
        _rig.WriteData(@"rules\ldap-rules.json");
        var start = _rig.Clock.GetUtcNow();
        // When
        var outcome = await _rig.CleanupAsync();
        // Then
        Assert.Equal(TimeSpan.FromSeconds(30), _rig.Clock.GetUtcNow() - start);
        Assert.Contains("경고: 서비스 멈춤 확인 (30초 안에 멈추지 않았습니다)", outcome.Lines);
        Assert.Contains("경고: 데이터 정리 (서비스가 멈추지 않아 건너뜁니다)", outcome.Lines);
        Assert.Equal(1, _rig.Unload.Raised);
        Assert.Equal(1, _rig.Filters.RemoveAllCalls);
        Assert.False(File.Exists(_rig.DataPath(".portal-token")));
        Assert.True(File.Exists(_rig.DataPath(@"rules\ldap-rules.json")));
        Assert.Equal(1, outcome.ExitCode);
    }

    // Scenario: INS-003/S-16 필터 지우기는 모두 지우기 결과를 그대로 싣고 실패해도 다음 단계로 간다
    [Theory]
    [Trait("Scenario", "INS-003/S-16")]
    [InlineData(true, 0u, "완료: Windows 필터 지우기 (filters-removed: decision=3 audit=3 sublayer=yes provider=yes)")]
    [InlineData(false, 0u, "완료: Windows 필터 지우기 (filters-removed: decision=0 audit=0 sublayer=no provider=no)")]
    [InlineData(false, 0x80320009u, "경고: Windows 필터 지우기 (Windows 필터 엔진 오류: 공급자 지우기 (오류 0x80320009))")]
    [InlineData(false, 0x00000005u, "경고: Windows 필터 지우기 (Windows 필터 엔진을 쓸 권한이 없습니다. 관리자 권한으로 실행하세요 (오류 0x00000005))")]
    public async Task Cleanup_FilterRemoval_ReportsResultAndContinues(bool hadObjects, uint error, string line)
    {
        // Given
        var count = hadObjects ? 3 : 0;
        var step = error == 0x00000005u ? PlatformFilterStep.OpenEngine : PlatformFilterStep.DeleteProvider;
        _rig.Filters.Result = error == 0
            ? EngineResult<EngineRemoval>.Ok(new EngineRemoval(new EngineCounts(count, count), hadObjects, hadObjects))
            : EngineResult<EngineRemoval>.Fail(new EngineFailure(step, error));
        // When
        var outcome = await _rig.CleanupAsync();
        // Then
        var lines = outcome.Lines.ToList();
        Assert.Contains(line, lines);
        Assert.StartsWith("완료: 포털 토큰 지우기", lines[lines.IndexOf(line) + 1], StringComparison.Ordinal);
    }

    // Scenario: INS-003/S-22 설치 입력값은 지움일 때만 지운다
    [Theory]
    [Trait("Scenario", "INS-003/S-22")]
    [InlineData("", "완료: 설치 입력값 지우기", false)]
    [InlineData("1", "완료: 설치 입력값 지우기 (KEEP_DATA=1이라 남깁니다)", true)]
    public async Task Cleanup_InstallSettings_AreDeletedOnlyWhenDataIsDeleted(string keep, string line, bool stays)
    {
        // Given
        _rig.Settings.Values["SERVER_PORTAL_URL"] = "https://p1.example";
        // When
        var outcome = await _rig.CleanupAsync(keep);
        // Then
        Assert.Contains(line, outcome.Lines);
        Assert.Equal(stays, _rig.Settings.KeyExists);
        Assert.Equal(stays ? 1 : 0, _rig.Settings.Values.Count);
    }

    // Scenario: INS-003/S-23 이벤트 로그 원본은 늘 지우고 실패하면 경고한다
    [Theory]
    [Trait("Scenario", "INS-003/S-23")]
    [InlineData("있다", "완료: 이벤트 로그 원본 지우기")]
    [InlineData("없다", "완료: 이벤트 로그 원본 지우기")]
    [InlineData("SecurityException", "경고: 이벤트 로그 원본 지우기 (SecurityException)")]
    public async Task Cleanup_EventSource_IsRemovedEvenWhenKeepingData(string state, string line)
    {
        // Given
        _rig.EventSources.Exists = state != "없다";
        _rig.EventSources.DeleteFailure = state == "SecurityException" ? new System.Security.SecurityException("거부") : null;
        // When
        var outcome = await _rig.CleanupAsync("1");
        // Then
        Assert.Contains(line, outcome.Lines);
        Assert.Equal(state == "있다" ? ["PurplexAgent"] : [], _rig.EventSources.Deleted);
    }

    // Scenario: INS-003/S-25 제거 기록은 마지막 줄이 종료 코드이고 토큰 값이 없으며 못 써도 종료 코드는 그대로다
    [Fact]
    [Trait("Scenario", "INS-003/S-25")]
    public async Task Cleanup_LogCannotBeWritten_KeepsExitCodeAndNeverPrintsToken()
    {
        // Given
        _rig.WriteData(".portal-token", SetupSamples.UpgradeToken);
        _rig.Filters.Result = EngineResult<EngineRemoval>.Fail(new EngineFailure(PlatformFilterStep.DeleteProvider, 0x80320009));
        _rig.SetupFiles = new FailingSetupFiles(_rig.SetupFiles, _rig.LogPath, "디스크 오류");
        // When
        var outcome = await _rig.CleanupAsync();
        // Then
        Assert.Equal("종료 코드 1", outcome.Lines[^1]);
        Assert.DoesNotContain(outcome.Lines.Concat(outcome.ErrorLines), line => line.Contains(SetupSamples.UpgradeToken, StringComparison.Ordinal));
        Assert.Equal(1, outcome.ExitCode);
        Assert.False(File.Exists(_rig.LogPath));
    }
}
