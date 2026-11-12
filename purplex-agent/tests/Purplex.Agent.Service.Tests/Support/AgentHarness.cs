using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Tests.Fakes;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// 프로세스 안에서 에이전트를 부르는 도구. 환경 변수·실행 파일 폴더·컴퓨터 이름·ProgramData·콘솔을 모두 대체한다.
/// 실제 환경 변수, 실제 ProgramData, 서비스 등록을 건드리지 않는다.
/// </summary>
public sealed class AgentHarness : IDisposable
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    private AgentHarness(string? applicationDirectory)
    {
        Workspace = new TempFolder();
        ApplicationDirectory = applicationDirectory ?? Workspace.CreateDirectory("app");
        ProgramDataDirectory = Workspace.CreateDirectory("programdata");
        EnvironmentVariables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Captured = new CapturedConsole();
    }

    public TempFolder Workspace { get; }

    public string ApplicationDirectory { get; }

    public string ProgramDataDirectory { get; }

    public Dictionary<string, string> EnvironmentVariables { get; }

    public CapturedConsole Captured { get; }

    public string MachineName { get; set; } = "DC01";

    /// <summary>실행 환경이 서비스 모드인지(LDAP-002 BR-1). 기본은 콘솔 실행이다.</summary>
    public bool IsService { get; set; }

    /// <summary>프로세스 계정 이름(LDAP-002 BR-1).</summary>
    public string AccountName { get; set; } = "SYSTEM";

    /// <summary>실행 파일 폴더 = 테스트 출력 폴더. 복사된 purplex-rules.dll이 있다.</summary>
    public static AgentHarness WithRulesLibrary() => new(AppContext.BaseDirectory);

    /// <summary>실행 파일 폴더 = 비어 있는 임시 폴더(Workspace\app). purplex-rules.dll이 없다.</summary>
    public static AgentHarness WithEmptyApplicationFolder() => new(applicationDirectory: null);

    public ExecutionEnvironment CreateEnvironment() => new()
    {
        EnvironmentVariables = EnvironmentVariables,
        ApplicationDirectory = ApplicationDirectory,
        MachineName = MachineName,
        ProgramDataDirectory = ProgramDataDirectory,
        IsService = IsService,
        AccountName = AccountName,
    };

    /// <summary>명령 실행(validate·도움말·사용 오류)을 끝까지 돌리고 종료 코드를 돌려준다.</summary>
    public Task<int> RunAsync(params string[] arguments) =>
        new AgentProgram(CreateEnvironment(), Captured.Streams).RunAsync(arguments, CancellationToken.None);

    /// <summary>명령 실행을 끝까지 돌리되, 조립이 끝난 컨테이너 등록 위에 <paramref name="overrides"/>를 얹는다(예: Fake 필터 엔진). 뒤의 등록이 이긴다.</summary>
    public Task<int> RunWithServicesAsync(Action<IServiceCollection> overrides, params string[] arguments) =>
        new AgentProgram(CreateEnvironment(), Captured.Streams, overrides).RunAsync(arguments, CancellationToken.None);

    /// <summary>호스트를 시작하고, 시작되면 취소 토큰으로 멈춘 뒤 종료 코드를 돌려준다. 시작하지 못하고 끝나면 그 종료 코드다.</summary>
    public async Task<int> RunHostUntilStoppedAsync(params string[] arguments)
    {
        var program = new AgentProgram(CreateEnvironment(), Captured.Streams);
        using var stop = new CancellationTokenSource();
        var run = program.RunAsync(arguments, stop.Token);

        var first = await Task.WhenAny(program.Started, run).WaitAsync(WaitLimit);
        if (ReferenceEquals(first, run))
        {
            return await run;
        }

        await stop.CancelAsync();
        return await run.WaitAsync(WaitLimit);
    }

    public void Dispose()
    {
        Captured.Dispose();
        Workspace.Dispose();
    }
}
