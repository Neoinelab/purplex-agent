using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Service.Bootstrap;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// setup 명령을 임시 폴더에서 끝까지 돌리는 도구(INS-002 4장). 실제 Core와 파일 쓰기 어댑터를 조립하고, DPAPI·권한·함수 주소 계산·설치 입력값 레지스트리·서비스 환경 값만 가짜로 바꾼다.
/// 기대하는 조립: <c>ExecutionEnvironment.SymbolCacheDirectory</c>(기본 <c>C:\Symbols</c>)가 심볼 캐시 폴더이고,
/// 호스트 조립이 <c>ISetupFiles</c>·<c>ISetupSecurity</c>·<c>IMachineDataProtector</c>·<c>ISetupOffsets</c>·<c>IInstallSettingsStore</c>·
/// <c>IServiceEnvironment</c> 등록을 써서 <c>setup</c>을 실행한다.
/// </summary>
public sealed class InstallSetupRig : IDisposable
{
    public InstallSetupRig()
    {
        Harness = AgentHarness.WithEmptyApplicationFolder();
        // 하네스가 미리 만든 빈 데이터 폴더를 지워, 데이터 폴더가 아직 없는 처음 설치 상태로 시작한다.
        Directory.Delete(Harness.ProgramDataDirectory);
        Security = new FakeSetupSecurity { RealFolders = true };
    }

    public AgentHarness Harness { get; }

    public FakeSetupSecurity Security { get; }

    public FakeMachineProtector Protector { get; } = new();

    public FakeSetupOffsets Offsets { get; } = new();

    /// <summary>실제 HKLM을 건드리지 않게 설치 입력값 레지스트리는 늘 가짜다.</summary>
    public FakeInstallSettings Settings { get; } = new();

    /// <summary>실제 서비스 키를 건드리지 않게 서비스 환경 값 쓰기는 늘 가짜다.</summary>
    public FakeServiceEnvironment ServiceEnvironment { get; } = new();

    /// <summary>값이 있으면 파일 쓰기 어댑터를 이것으로 바꾼다. 없으면 실제 어댑터를 쓴다.</summary>
    public Func<ISetupFiles>? FilesFactory { get; set; }

    public string Install => Harness.ApplicationDirectory;

    public string Data => Harness.ProgramDataDirectory;

    public string Symbols => Harness.Workspace.PathOf("symbols");

    public string OverridePath => Path.Combine(Install, "appsettings.override.json");

    public string LogPath => Path.Combine(Data, "install-setup.log");

    public ExecutionEnvironment Environment => Harness.CreateEnvironment() with { SymbolCacheDirectory = Symbols };

    /// <summary><c>purplex-agent setup &lt;인수&gt;</c>를 돌리고 종료 코드를 돌려준다.</summary>
    public Task<int> RunSetupAsync(IEnumerable<string> arguments) => RunAsync(["setup", .. arguments]);

    public Task<int> RunAsync(IReadOnlyList<string> commandLine)
    {
        var program = new AgentProgram(Environment, Harness.Captured.Streams, Override);
        return program.RunAsync(commandLine, CancellationToken.None);
    }

    public string[] LogLines() => File.ReadAllText(LogPath).TrimEnd('\r', '\n').Split(["\r\n", "\n"], StringSplitOptions.None);

    public void Dispose() => Harness.Dispose();

    private void Override(IServiceCollection services)
    {
        services.AddSingleton<ISetupSecurity>(Security);
        services.AddSingleton<IMachineDataProtector>(Protector);
        services.AddSingleton<ISetupOffsets>(Offsets);
        services.AddSingleton<IInstallSettingsStore>(Settings);
        services.AddSingleton<IServiceEnvironment>(ServiceEnvironment);
        if (FilesFactory is { } factory)
        {
            services.AddSingleton<ISetupFiles>(factory());
        }
    }
}
