using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Commands;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Uninstall;
using Purplex.Agent.Service.Tests.Fakes;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 제거 표시 파일이 서비스의 종료 메시지와 정리 명령을 잇는다(INS-003 5장).
/// 대체: 프로세스 계정, 서비스 상태, 빼기 신호, LSASS 모듈 목록, 필터 엔진, 설치 입력값 레지스트리, 이벤트 로그 원본, 폴더 소유자(가짜).
/// 파일은 임시 폴더의 실제 파일이고 파일 어댑터는 실제 조립의 것이다. 기대하는 조립: 위 포트가 모두 인터페이스로 등록되어 덮어쓸 수 있다.
/// </summary>
public sealed class UninstallFeature : IDisposable
{
    private const string LeftoverWarning = "남아 있던 제거 표시 파일을 지웠습니다 (제거가 끝나지 않은 것으로 봅니다)";

    private readonly AgentHarness _harness = AgentHarness.WithEmptyApplicationFolder();
    private readonly FakeRunningAccount _account = new();
    private readonly FakeUnloadTrigger _unload = new();
    private readonly ScriptedFilterRemoval _filters = new();
    private readonly FakeInstallSettings _settings = new();
    private readonly FakeEventSources _eventSources = new();

    public void Dispose() => _harness.Dispose();

    private string DataPath(string relative) => Path.Combine(_harness.ProgramDataDirectory, relative);

    private string MarkerPath => DataPath("uninstall-pending.flag");

    private Task<int> Run(params string[] arguments) => _harness.RunWithServicesAsync(
        services =>
        {
            services.AddSingleton<ISetupSecurity>(new FakeSetupSecurity { RealFolders = true });
            services.AddSingleton<IRunningAccount>(_account);
            services.AddSingleton<IAgentServiceProbe>(new FakeAgentServiceProbe());
            services.AddSingleton<IUnloadTrigger>(_unload);
            services.AddSingleton<ILsassModuleList>(new FakeLsassModules(TimeProvider.System));
            services.AddSingleton<IPlatformFilterEngine>(_filters);
            services.AddSingleton<IInstallSettingsStore>(_settings);
            services.AddSingleton<IEventSourceRegistry>(_eventSources);
        },
        arguments);

    private static PortalRig NewPortalRig(FakeUnloadTrigger trigger, FakePlatformFilterEngine engine) => new(new PortalRigOptions
    {
        RealUninstallState = true,
        Customize = services =>
        {
            services.AddSingleton<IUnloadTrigger>(trigger);
            services.AddSingleton<IPlatformFilterEngine>(engine);
        },
    });

    // Scenario: INS-003/S-26 서비스가 멈출 때 표시 파일이 있으면 unregister를 보낸다
    [Theory]
    [Trait("Scenario", "INS-003/S-26")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Stop_MarkerFile_DecidesUnregisterOrOffHeartbeat(bool marker)
    {
        // Given
        var engine = new FakePlatformFilterEngine().WithProviderAndSublayer();
        using var rig = NewPortalRig(_unload, engine);
        await rig.StartConnectedAsync();
        rig.Host.WaitForPaths();
        if (marker)
        {
            File.WriteAllBytes(Path.Combine(rig.Host.ProgramData, "uninstall-pending.flag"), []);
        }

        var connection = rig.Portal.Latest!;
        // When
        var finished = rig.StopWithoutAdvancing();
        // Then
        Assert.True(finished);
        var unregisters = connection.Sent.Count(text => PortalProbe.Type(text) == "unregister");
        var offHeartbeats = connection.Sent.Count(text => PortalProbe.Type(text) == "heartbeat" && PortalProbe.PayloadText(text, "status") == "off");
        Assert.Equal(marker ? 1 : 0, unregisters);
        Assert.Equal(marker ? 0 : 1, offHeartbeats);
        Assert.Equal(0, _unload.Raised);
        Assert.True(engine.ProviderExists && engine.SublayerExists, "서비스는 필터를 모두 지우지 않아야 합니다");
    }

    // Scenario: INS-003/S-27 서비스가 시작할 때 남은 표시 파일을 지우고 경고를 남긴다
    [Fact]
    [Trait("Scenario", "INS-003/S-27")]
    public async Task Start_LeftoverMarker_IsDeletedWithWarning()
    {
        // Given
        using var rig = NewPortalRig(_unload, new FakePlatformFilterEngine());
        var marker = Path.Combine(rig.Host.ProgramData, "uninstall-pending.flag");
        File.WriteAllBytes(marker, []);
        // When
        await rig.StartAsync();
        // Then
        Assert.True(PortalRig.WaitUntil(() => rig.Log.CountOf("WRN", LeftoverWarning) == 1), "남은 표시 파일 경고가 없습니다");
        Assert.False(File.Exists(marker));
        rig.StopWithoutAdvancing();
    }

    // Scenario: INS-003/S-28 prepare와 cancel은 표시 파일을 만들고 지우며 SYSTEM이 아니면 아무것도 하지 않는다
    [Theory]
    [Trait("Scenario", "INS-003/S-28")]
    [InlineData("S-1-5-18", false, "prepare", "완료: 제거 표시 파일", 0, true)]
    [InlineData("S-1-5-18", true, "cancel", "완료: 제거 표시 파일 지우기", 0, false)]
    [InlineData("S-1-5-18", false, "cancel", "완료: 제거 표시 파일 지우기", 0, false)]
    [InlineData("S-1-5-32-544", false, "prepare", "사용 오류: uninstall은 설치 프로그램만 실행합니다", 2, false)]
    [InlineData("S-1-5-32-544", true, "cleanup KEEP_DATA=", "사용 오류: uninstall은 설치 프로그램만 실행합니다", 2, true)]
    public async Task Uninstall_PrepareAndCancel_ActOnlyForSystem(string sid, bool before, string command, string line, int code, bool after)
    {
        // Given
        _account.Sid = sid;
        if (before)
        {
            File.WriteAllBytes(MarkerPath, []);
        }

        // When
        var exitCode = await Run(["uninstall", .. command.Split(' ')]);
        // Then
        var written = code == 2 ? _harness.Captured.ErrorLines : _harness.Captured.OutputLines;
        Assert.Equal([line], written);
        Assert.Equal(code, exitCode);
        Assert.Equal(after, File.Exists(MarkerPath));
        Assert.Equal(0, _filters.RemoveAllCalls);
    }

    // Scenario: INS-003/S-29 정리 명령은 필터 지우기가 실패해도 끝까지 가고 제거 기록을 남긴다
    [Fact]
    [Trait("Scenario", "INS-003/S-29")]
    public async Task Cleanup_FilterRemovalFails_RunsAllStepsAndLeavesOnlyLog()
    {
        // Given
        File.WriteAllBytes(MarkerPath, []);
        File.WriteAllText(DataPath(".portal-token"), "x");
        Directory.CreateDirectory(DataPath("rules"));
        File.WriteAllText(DataPath(@"rules\ldap-rules.json"), "{}");
        _filters.Result = EngineResult<EngineRemoval>.Fail(new EngineFailure(PlatformFilterStep.DeleteProvider, 0x80320009));
        // When
        var exitCode = await Run("uninstall", "cleanup", "KEEP_DATA=");
        // Then
        Assert.Equal(1, exitCode);
        var log = File.ReadAllText(DataPath("uninstall.log")).TrimEnd('\r', '\n').Split(["\r\n", "\n"], StringSplitOptions.None);
        var steps = log.Where(item => item.StartsWith("완료: ", StringComparison.Ordinal) || item.StartsWith("경고: ", StringComparison.Ordinal))
            .Select(item => item[4..].Split(" (")[0]);
        Assert.Equal(
            ["서비스 멈춤 확인", "제거 표시 파일", "LDAP DLL 빼기", "Windows 필터 지우기", "포털 토큰 지우기", "데이터 정리", "설치 입력값 지우기", "이벤트 로그 원본 지우기"],
            steps);
        Assert.Equal("종료 코드 1", log[^1]);
        Assert.Equal(log, _harness.Captured.OutputLines);
        Assert.Equal(["uninstall.log"], Directory.GetFileSystemEntries(_harness.ProgramDataDirectory).Select(path => Path.GetFileName(path)));
    }

    // Scenario: INS-003/S-31 도움말에 uninstall이 없고 다른 명령의 해석은 그대로다
    [Fact]
    [Trait("Scenario", "INS-003/S-31")]
    public async Task Help_HidesUninstallAndKeepsOtherCommands()
    {
        // Given
        string[][] commands =
            [["validate", "a.json"], ["injection"], ["filters"], ["filters", "remove"], ["status"], ["offsets"], ["setup", "A=1"]];
        // When
        var exitCode = await _harness.RunAsync("--help");
        // Then
        Assert.Equal(0, exitCode);
        Assert.NotEmpty(_harness.Captured.OutputLines);
        Assert.DoesNotContain(_harness.Captured.OutputLines, line => line.Contains("uninstall", StringComparison.Ordinal));
        Assert.Equal(
            [ExecutionKind.Validate, ExecutionKind.Injection, ExecutionKind.Filters, ExecutionKind.FiltersRemove, ExecutionKind.Status, ExecutionKind.Offsets, ExecutionKind.Setup],
            commands.Select(command => CommandLineInterpreter.Interpret(command).Kind));
        Assert.Equal(ExecutionKind.Uninstall, CommandLineInterpreter.Interpret(["uninstall", "prepare"]).Kind);
    }
}
