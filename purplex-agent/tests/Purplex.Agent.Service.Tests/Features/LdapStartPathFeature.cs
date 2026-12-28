using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 에이전트는 허락된 환경에서만, 정해진 순서로 LDAP 보호를 시작한다(LDAP-002 BR-1, BR-54, BR-56).
/// 실제 Core·Service 조립 위에 포트(파일 감시, 제거 신호, 파이프, 주입, 표시 파일, 심볼)만 Fake로 바꿔 끼운다.
/// </summary>
public sealed class LdapStartPathFeature
{
    private const string Prefix = "DLL not injected into LSASS: ";

    // Scenario: LDAP-002/S-02 서비스 모드가 아닌 호스트는 전역 객체도 파일도 건드리지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-02")]
    public async Task Lifecycle_NotServiceMode_TouchesNoPortAndReadsNoRulesFile()
    {
        // Given
        using var rig = new ProtectionHostRig(isService: false);
        // When
        await rig.Lifecycle.StartAsync(CancellationToken.None);
        await rig.Lifecycle.StopAsync(CancellationToken.None);
        // Then
        Assert.Empty(rig.Order.Calls);
        Assert.Equal(0, rig.Effects.Writes);
        Assert.Empty(rig.Symbols.Opened);
        Assert.Empty(rig.Marker.Writes);
        Assert.Equal(0, rig.Files.RulesFileReads);
    }

    // Scenario: LDAP-002/S-55 시작 경로가 BR-56의 순서로 돈다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-55")]
    public void Runner_ServiceMode_CallsPortsInSpecOrderWithOffsetsFirstInRuleSelection()
    {
        // Given
        using var rig = new ProtectionHostRig();
        // When
        rig.Finish(rig.Runner.RunAsync(CancellationToken.None));
        // Then
        var order = new[]
        {
            "파일 감시 시작", "함수 위치 계산", "규칙 파일 읽기", "거부 오류 로그", "제거 신호 끄기", "첫 문서 쓰기",
            "파이프 서버 시작", "주기 처리와 consumer 시작", "후보 프로세스 읽기", "ntdsai 빌드 확인", "주입 시도",
        };
        var firstIndexes = order.Select(call => rig.Order.Calls.ToList().IndexOf(call)).ToList();
        Assert.DoesNotContain(-1, firstIndexes);
        Assert.Equal(firstIndexes.Order().ToList(), firstIndexes);
    }

    // Scenario: LDAP-002/S-60 함수 위치를 못 구하면 새 주입을 하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-60")]
    public void Runner_OffsetsFailAndDllAbsent_DoesNotInjectAndSetsBothReasons()
    {
        // Given
        using var rig = new ProtectionHostRig();
        rig.Rules.OffsetsAvailable = false;
        // When
        var run = rig.Runner.RunAsync(CancellationToken.None);
        rig.Finish(run);
        // Then
        Assert.Equal(0, rig.Attempt.Calls);
        Assert.Equal(Prefix + "함수 위치를 구하지 못했습니다", rig.InjectionReason);
        Assert.Contains("LDAP rules not applied by hook: 함수 위치를 구하지 못했습니다", rig.Reasons.Current);
        Assert.Equal(TaskStatus.RanToCompletion, run.Status);
    }

    // Scenario: LDAP-002/S-61 함수 위치를 못 구해도 DLL이 이미 있으면 연결을 유지한다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-61")]
    public void Runner_OffsetsFailButDllPresent_EntersReconnectPathWithoutInjectionReason()
    {
        // Given
        using var rig = new ProtectionHostRig();
        rig.Rules.OffsetsAvailable = false;
        rig.Port.DllLoaded = true;
        // When
        rig.Finish(rig.Runner.RunAsync(CancellationToken.None));
        // Then
        Assert.Equal(0, rig.Attempt.Calls);
        Assert.Contains("LDAP DLL이 30초 안에 다시 연결되지 않았습니다. 배경에서 계속 기다립니다", rig.Log.Warnings);
        Assert.Null(rig.InjectionReason);
    }
}
