using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Startup;

/// <summary>
/// RunAsPPL 서버의 주입(LDAP-004 BR-8~BR-12). 보호 여부는 <c>IInjectionAttempt.ReadProtection(InjectionRequest)</c>가 읽고
/// (<c>ProtectionRead.No</c>·<c>Yes</c>·<c>Unknown(int errorCode)</c>), <c>NewInjectionPath.InjectAsync</c>가 표시를 보기 전에 판단한다.
/// 시도 첫 단계의 모듈 목록 읽기 실패는 <c>AttemptResult.FirstReadFailure(int errorCode)</c>(<c>IsCertainFailure</c>가 true)다.
/// </summary>
public sealed class RunAsPplInjectionTests
{
    private const string ProtectedReason = "LSASS가 보호 프로세스라 주입을 건너뛰었습니다 (RunAsPPL 확인 필요)";
    private const string ProtectedWarning = "LSASS가 보호 프로세스로 실행 중이라 DLL을 주입하지 않습니다. 서버의 RunAsPPL 설정을 확인하세요";
    private const string UnknownWarning = "LSASS의 보호 여부를 읽지 못했습니다 (오류 5). 주입을 시도합니다";

    private static bool InjectOnce(PathRig rig) => rig.Drive(rig.NewPath.InjectAsync(rig.Request, CancellationToken.None));

    private static IEnumerable<string> ProtectionWarnings(PathRig rig) =>
        rig.Log.Warnings.Where(line => line.StartsWith("LSASS", StringComparison.Ordinal));

    private static AttemptResult FailureAt(string step, int code) => step switch
    {
        "시도 첫 단계 읽기" => AttemptResult.FirstReadFailure(code),
        "8단계 읽기" => AttemptResult.Failure(AttemptSteps.ReadModules, code),
        _ => AttemptResult.Failure(step, code),
    };

    // Scenario: LDAP-004/S-08 LSASS가 보호 프로세스이면 표시를 건드리지 않고 주입하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-004/S-08")]
    public void InjectAsync_ProtectedLsass_LeavesTheMarkerAloneAndDoesNotInject()
    {
        var marker = FakeCrashMarkerFile.WithValue(2);
        var attempt = new FakeInjectionAttempt { Protection = ProtectionRead.Yes };
        var rig = new PathRig(marker, attempt);

        var injected = InjectOnce(rig);

        Assert.False(injected);
        Assert.Equal(0, marker.ReadCalls);
        Assert.Empty(marker.Writes);
        Assert.Equal(0, marker.DeleteCalls);
        Assert.Equal(2, marker.Value);
        Assert.Equal(0, attempt.Calls);
        Assert.Equal(PathRig.InjectionPrefix + ProtectedReason, rig.InjectionReason);
        Assert.Equal([ProtectedWarning], ProtectionWarnings(rig));
    }

    // Scenario: LDAP-004/S-09 보호 여부에 따라 표시와 주입이 정해진다
    [Theory]
    [Trait("Scenario", "LDAP-004/S-09")]
    [InlineData("예", null, 0, ProtectedWarning)]
    [InlineData("아니요", 1, 1, null)]
    [InlineData("모름", 1, 1, UnknownWarning)]
    public void InjectAsync_ByProtectionRead_DecidesMarkerWriteAttemptsAndWarning(string state, int? written, int attempts, string? warning)
    {
        var attempt = new FakeInjectionAttempt
        {
            Protection = state switch
            {
                "예" => ProtectionRead.Yes,
                "아니요" => ProtectionRead.No,
                _ => ProtectionRead.Unknown(5),
            },
        };
        var marker = FakeCrashMarkerFile.WithValue(null);
        var rig = new PathRig(marker, attempt);

        InjectOnce(rig);

        Assert.Equal(written is null ? [] : new List<int> { written.Value }, marker.Writes);
        Assert.Equal(attempts, attempt.Calls);
        Assert.Equal(warning is null ? [] : new List<string> { warning }, ProtectionWarnings(rig).ToList());
    }

    // Scenario: LDAP-004/S-10 시도 첫 단계 읽기 실패만 확실한 실패로 세어 표시를 되돌린다
    [Theory]
    [Trait("Scenario", "LDAP-004/S-10")]
    [InlineData(null, "시도 첫 단계 읽기,시도 첫 단계 읽기,시도 첫 단계 읽기", null)]
    [InlineData(2, "대상 열기,시도 첫 단계 읽기,대상 열기", 2)]
    [InlineData(null, "스레드 대기,시도 첫 단계 읽기,시도 첫 단계 읽기", 1)]
    [InlineData(null, "대상 열기,8단계 읽기,대상 열기", 1)]
    public void InjectAsync_ThreeFailures_CountsOnlyFirstStepReadAsCertain(int? before, string steps, int? after)
    {
        var attempt = FakeInjectionAttempt.FailingAt(steps.Split(','));
        var rig = new PathRig(FakeCrashMarkerFile.WithValue(before), attempt);

        InjectOnce(rig);

        Assert.Equal(3, attempt.Calls);
        Assert.Equal(after, rig.Marker.Value);
    }

    // Scenario: LDAP-004/S-11 RunAsPPL 안내는 대상을 열기 전 접근 거부에만 붙는다
    [Theory]
    [Trait("Scenario", "LDAP-004/S-11")]
    [InlineData("시도 첫 단계 읽기", 5, "주입 실패 (단계 모듈 목록 읽기, 오류 5, RunAsPPL 확인 필요)")]
    [InlineData(AttemptSteps.OpenTarget, 5, "주입 실패 (단계 대상 열기, 오류 5, RunAsPPL 확인 필요)")]
    [InlineData("시도 첫 단계 읽기", 87, "주입 실패 (단계 모듈 목록 읽기, 오류 87)")]
    [InlineData("8단계 읽기", 5, "주입 실패 (단계 모듈 목록 읽기, 오류 5)")]
    public void InjectAsync_ThreeFailuresAtOneStep_AddsRunAsPplHintOnlyBeforeTheTargetIsOpened(string step, int code, string reason)
    {
        var rig = new PathRig(FakeCrashMarkerFile.WithValue(null), new FakeInjectionAttempt(FailureAt(step, code)));

        InjectOnce(rig);

        Assert.Equal(PathRig.InjectionPrefix + reason, rig.InjectionReason);
    }

    // Scenario: LDAP-004/S-12 보호 여부를 모르는 RunAsPPL 서버를 네 번 시작해도 크래시 반복 사유가 나오지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-004/S-12")]
    public void InjectAsync_UnknownProtectionAndFirstStepAccessDenied_NeverReportsACrashLoopInFourStarts()
    {
        var attempt = new FakeInjectionAttempt(AttemptResult.FirstReadFailure(5)) { Protection = ProtectionRead.Unknown(5) };
        var marker = FakeCrashMarkerFile.WithValue(null);
        var rig = new PathRig(marker, attempt);
        var reasons = new List<string?>();

        for (var start = 0; start < 4; start++)
        {
            InjectOnce(rig);
            reasons.Add(rig.InjectionReason);
        }

        Assert.Null(marker.Value);
        Assert.Equal(
            Enumerable.Repeat<string?>(PathRig.InjectionPrefix + "주입 실패 (단계 모듈 목록 읽기, 오류 5, RunAsPPL 확인 필요)", 4),
            reasons);
    }
}
