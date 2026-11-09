using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Features;

/// <summary>
/// Feature: 크래시가 반복되면 에이전트가 주입을 멈춘다(LDAP-002 3.9절).
/// 계약: <c>NewInjectionPath.InjectAsync(InjectionRequest, CancellationToken)</c>는 표시 확인과 주입 시도(재시도 포함)까지 하고
/// 주입 시도가 성공했을 때만 true를 돌려준다. 표시 때문에 멈추면 주입 자리(<c>StatusReasonSlot.Injection</c>)에 사유를 켠다.
/// </summary>
public sealed class CrashLoopGuardFeature
{
    private const string P = @"C:\ProgramData\PurpleXAgent\ldap-start-marker.json";

    // Scenario: LDAP-002/S-43 연속 시작 수에 따라 주입하거나 건너뛴다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-43")]
    [InlineData(null, 1, true, null)]
    [InlineData(1, 2, true, null)]
    [InlineData(2, 3, true, null)]
    [InlineData(3, null, false, "DLL not injected into LSASS: 크래시 반복이 의심되어 주입을 건너뛰었습니다 (연속 시작 3번, 표시 파일 " + P + ")")]
    public void InjectAsync_ByConsecutiveStartsBefore_WritesIncrementedValueAndInjectsOrSkips(
        int? before, int? written, bool injects, string? reason)
    {
        // Given
        var rig = new PathRig(FakeCrashMarkerFile.WithValue(before), new FakeInjectionAttempt());
        // When
        rig.Drive(rig.NewPath.InjectAsync(rig.Request, CancellationToken.None));
        // Then
        Assert.Equal(written is null ? [] : [written.Value], rig.Marker.Writes);
        Assert.Equal(injects, rig.Attempt.Calls > 0);
        Assert.Equal(reason, rig.InjectionReason);
    }
}
