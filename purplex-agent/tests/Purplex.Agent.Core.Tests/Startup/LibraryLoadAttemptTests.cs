using System.Text;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Startup;

public sealed class LibraryLoadAttemptTests
{
    [Fact]
    [Trait("Scenario", "LDAP-002/S-36")]
    public void Run_LoadConfirmed_UsesUnicodeAndReleasesResources()
    {
        var port = new RecordingLoadPort();

        var result = new LibraryLoadAttempt(port).Run(new InjectionRequest(42, @"C:\보호\purplex-ldap.dll"));

        Assert.True(result.Succeeded);
        Assert.Equal(Encoding.Unicode.GetBytes(@"C:\보호\purplex-ldap.dll" + '\0'), port.WrittenBytes);
        Assert.Contains("메모리 해제", port.Calls);
        Assert.Collection(port.Closed, value => Assert.Equal(30, value), value => Assert.Equal(10, value));
        // BR-35의 1~9 순서 전체(모듈 목록 읽기는 1번과 8번에 두 번).
        Assert.Equal(
            [
                AttemptSteps.ReadModules,
                AttemptSteps.OpenTarget,
                AttemptSteps.Allocate,
                AttemptSteps.WritePath,
                AttemptSteps.GetAddress,
                AttemptSteps.CreateThread,
                AttemptSteps.WaitThread,
                AttemptSteps.ReadModules,
                "메모리 해제",
            ],
            port.Calls);
    }

    [Theory]
    [Trait("Scenario", "LDAP-002/S-37")]
    [InlineData(AttemptSteps.ReadModules, false, false)]
    [InlineData(AttemptSteps.OpenTarget, false, false)]
    [InlineData(AttemptSteps.Allocate, false, true)]
    [InlineData(AttemptSteps.WritePath, true, true)]
    [InlineData(AttemptSteps.GetAddress, true, true)]
    [InlineData(AttemptSteps.CreateThread, true, true)]
    [InlineData(AttemptSteps.CheckModule, true, true)]
    public void Run_StageFails_ReleasesOnlyAcquiredResources(string step, bool freesMemory, bool closesTarget)
    {
        var port = new RecordingLoadPort { Failure = step };

        var result = new LibraryLoadAttempt(port).Run(new InjectionRequest(42, @"C:\purplex-ldap.dll"));

        Assert.False(result.Succeeded);
        Assert.Equal(step, result.Step);
        Assert.Equal(freesMemory, port.Calls.Contains("메모리 해제"));
        Assert.Equal(closesTarget, port.Closed.Contains(10));
    }

    // Scenario: LDAP-002/S-37 한 단계가 실패하면 뒤 단계로 가지 않고 정리한다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-37")]
    [InlineData(AttemptSteps.ReadModules, 5, "주입 실패 (단계 모듈 목록 읽기, 오류 5, RunAsPPL 확인 필요)")]
    [InlineData(AttemptSteps.OpenTarget, 5, "주입 실패 (단계 대상 열기, 오류 5, RunAsPPL 확인 필요)")]
    [InlineData(AttemptSteps.OpenTarget, 87, "주입 실패 (단계 대상 열기, 오류 87)")]
    [InlineData(AttemptSteps.Allocate, 8, "주입 실패 (단계 메모리 할당, 오류 8)")]
    [InlineData(AttemptSteps.WritePath, 299, "주입 실패 (단계 경로 쓰기, 오류 299)")]
    [InlineData(AttemptSteps.GetAddress, 127, "주입 실패 (단계 함수 주소 얻기, 오류 127)")]
    [InlineData(AttemptSteps.CreateThread, 8, "주입 실패 (단계 스레드 만들기, 오류 8)")]
    [InlineData(AttemptSteps.CheckModule, 0, "주입 실패 (단계 모듈 확인, 오류 0)")]
    public void Run_StageFails_ReasonTextMatchesTheTable(string step, int code, string reason)
    {
        var port = new RecordingLoadPort { Failure = step, ErrorCode = code };

        var result = new LibraryLoadAttempt(port).Run(new InjectionRequest(42, @"C:\purplex-ldap.dll"));

        Assert.Equal(reason, InjectionReasons.InjectionFailed(result));
    }

    // Scenario: LDAP-004/S-10 시도 첫 단계 읽기 실패만 확실한 실패로 세어 표시를 되돌린다
    [Fact]
    [Trait("Scenario", "LDAP-004/S-10")]
    public void Run_FirstModuleReadFails_IsACertainFailure()
    {
        var port = new RecordingLoadPort { Failure = AttemptSteps.ReadModules };

        var result = new LibraryLoadAttempt(port).Run(new InjectionRequest(42, @"C:\purplex-ldap.dll"));

        Assert.Equal(AttemptSteps.ReadModules, result.Step);
        Assert.True(result.IsCertainFailure);
    }

    // Scenario: LDAP-004/S-10 시도 첫 단계 읽기 실패만 확실한 실패로 세어 표시를 되돌린다
    [Fact]
    [Trait("Scenario", "LDAP-004/S-10")]
    public void Run_ModuleReadAfterTheThreadFails_IsAnUnknownResultWithTheSameStepName()
    {
        var port = new RecordingLoadPort { FailLaterRead = true };

        var result = new LibraryLoadAttempt(port).Run(new InjectionRequest(42, @"C:\purplex-ldap.dll"));

        Assert.Equal(AttemptSteps.ReadModules, result.Step);
        Assert.False(result.IsCertainFailure);
        Assert.Equal(AttemptSteps.WaitThread, port.Calls[6]);
    }

    // Scenario: LDAP-004/S-08 LSASS가 보호 프로세스이면 표시를 건드리지 않고 주입하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-004/S-08")]
    public void ReadProtection_ForwardsThePortValue()
    {
        var port = new RecordingLoadPort { Protection = ProtectionRead.Yes };

        var read = new LibraryLoadAttempt(port).ReadProtection(new InjectionRequest(42, @"C:\purplex-ldap.dll"));

        Assert.Equal(ProtectionRead.Yes, read);
        Assert.Empty(port.Calls);
    }

    [Theory]
    [Trait("Scenario", "LDAP-002/S-38")]
    [InlineData(WaitOutcome.TimedOut)]
    [InlineData(WaitOutcome.Failed)]
    public void Run_ThreadCompletionUnknown_KeepsRemotePath(WaitOutcome outcome)
    {
        var port = new RecordingLoadPort { Wait = outcome };

        var result = new LibraryLoadAttempt(port).Run(new InjectionRequest(42, @"C:\purplex-ldap.dll"));

        Assert.Equal(AttemptSteps.WaitThread, result.Step);
        Assert.DoesNotContain("메모리 해제", port.Calls);
        Assert.Collection(port.Closed, value => Assert.Equal(30, value), value => Assert.Equal(10, value));
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-36")]
    public void Run_AlreadyLoaded_DoesNotOpenTarget()
    {
        var port = new RecordingLoadPort { AlreadyLoaded = true };

        var result = new LibraryLoadAttempt(port).Run(new InjectionRequest(42, @"C:\purplex-ldap.dll"));

        Assert.True(result.Succeeded);
        Assert.Equal("모듈 목록 읽기", Assert.Single(port.Calls));
    }
}
