using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Uninstall;

namespace Purplex.Agent.Core.Tests.InstallSetup;

/// <summary>
/// LDAP DLL 빼기 대기 판단(INS-003 BR-22~BR-25). 기대하는 계약:
/// <c>new LdapUnloadStep(trigger, modules, timeProvider).RunAsync(dllPath, token)</c>이 결과 줄 하나를 돌려준다.
/// </summary>
public sealed class LdapUnloadStepTests
{
    private const string DllPath = @"C:\Fake\Program Files\PurpleXAgent\purplex-ldap.dll";
    private const string UpperDllPath = @"C:\Fake\Program Files\PurpleXAgent\PURPLEX-LDAP.DLL";

    // 폴더가 다른 같은 이름의 DLL은 우리 것이 아니다.
    private const string OtherDllPath = @"C:\Other\purplex-ldap.dll";

    private const string Absent = "완료: LDAP DLL 빼기 (LSASS에 DLL이 없습니다)";
    private const string Removed = "완료: LDAP DLL 빼기";
    private const string Stuck = "경고: LDAP DLL 빼기 (30초 안에 빠지지 않았습니다. 재부팅하면 사라집니다)";

    private readonly ManualTimeProvider _clock = new();
    private readonly FakeUnloadTrigger _trigger = new();
    private readonly FakeLsassModules _modules;

    public LdapUnloadStepTests()
    {
        _modules = new FakeLsassModules(_clock);
    }

    private Task<string> Run() => UninstallRig.DriveAsync(
        new LdapUnloadStep(_trigger, _modules, _clock).RunAsync(DllPath, CancellationToken.None), _clock);

    private static Func<TimeSpan, LsassModulePaths> ScriptFor(string modules) => elapsed => modules switch
    {
        "처음부터 없음" => FakeLsassModules.Loaded(OtherDllPath),
        "5초 뒤 사라짐" => elapsed < TimeSpan.FromSeconds(5) ? FakeLsassModules.Loaded(OtherDllPath, DllPath) : FakeLsassModules.Loaded(OtherDllPath),
        "대문자 경로가 5초 뒤 사라짐" => elapsed < TimeSpan.FromSeconds(5) ? FakeLsassModules.Loaded(UpperDllPath) : FakeLsassModules.Loaded(),
        "읽기 실패" => FakeLsassModules.Unreadable(5),
        _ => FakeLsassModules.Loaded(DllPath),
    };

    // Scenario: INS-003/S-14 LDAP DLL 빼기 결과 줄은 상황마다 정해져 있다
    [Theory]
    [Trait("Scenario", "INS-003/S-14")]
    [InlineData(0u, "처음부터 없음", Absent, 1)]
    [InlineData(2u, "처음부터 없음", Absent, 0)]
    [InlineData(0u, "5초 뒤 사라짐", Removed, 1)]
    [InlineData(0u, "대문자 경로가 5초 뒤 사라짐", Removed, 1)]
    [InlineData(0u, "계속 있음", Stuck, 1)]
    [InlineData(2u, "계속 있음", "경고: LDAP DLL 빼기 (빼기 신호를 열지 못했습니다: 오류 0x00000002)", 0)]
    [InlineData(0u, "읽기 실패", "경고: LDAP DLL 빼기 (LSASS 모듈 목록을 읽지 못했습니다: 오류 0x00000005)", 1)]
    public async Task Run_SignalAndModules_DecideTheLine(uint openError, string modules, string line, int raised)
    {
        // Given
        _trigger.OpenError = openError;
        _modules.Script = ScriptFor(modules);
        // When
        var result = await Run();
        // Then
        Assert.Equal(line, result);
        Assert.Equal(raised, _trigger.Raised);
    }

    // Scenario: INS-003/S-15 DLL 빼기는 500밀리초마다 확인하고 30초에서 기다리기를 멈춘다
    [Fact]
    [Trait("Scenario", "INS-003/S-15")]
    public async Task Run_DllStays_ChecksEveryHalfSecondAndGivesUpAtThirtySeconds()
    {
        // Given
        _modules.Script = ScriptFor("계속 있음");
        var start = _clock.GetUtcNow();
        // When
        var result = await Run();
        // Then
        Assert.Equal(Enumerable.Range(0, 61).Select(tick => TimeSpan.FromMilliseconds(tick * 500)), _modules.ReadAt);
        Assert.Equal(TimeSpan.FromSeconds(30), _clock.GetUtcNow() - start);
        Assert.Equal(Stuck, result);
        Assert.Equal(1, _trigger.Raised);
    }
}
