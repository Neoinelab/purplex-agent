using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Commands;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Commands;
using Purplex.Agent.Service.Hosting;

namespace Purplex.Agent.Service;

/// <summary>인수에 따라 호스트 실행과 명령 실행을 나눈다. 환경과 콘솔을 주입받아 프로세스 전역을 건드리지 않는다.</summary>
public sealed class AgentProgram
{
    private readonly ExecutionEnvironment _environment;
    private readonly ConsoleStreams _console;
    private readonly Action<IServiceCollection>? _portOverrides;
    private readonly HostStartSignal _signal = new();

    /// <param name="environment">실행 환경.</param>
    /// <param name="console">표준 출력·오류.</param>
    /// <param name="portOverrides">조립이 끝난 등록 위에 덮어쓸 포트. 시험이 Windows 필터 엔진 대신 Fake를 끼울 때 쓴다.</param>
    public AgentProgram(ExecutionEnvironment environment, ConsoleStreams console, Action<IServiceCollection>? portOverrides = null)
    {
        _environment = environment;
        _console = console;
        _portOverrides = portOverrides;
    }

    /// <summary>호스트 실행에서 시작 로그를 쓴 뒤 완료된다. 설정 오류로 끝나면 완료되지 않는다.</summary>
    public Task Started => _signal.Started;

    public async Task<int> RunAsync(IReadOnlyList<string> arguments, CancellationToken stopToken)
    {
        var plan = CommandLineInterpreter.Interpret(arguments);
        await using var composition = AgentComposition.Create(_environment, _console, new CompositionOptions(_signal, _portOverrides));

        return plan.Kind switch
        {
            ExecutionKind.Host => await composition.Host.RunAsync(plan.SettingsArguments, stopToken),
            ExecutionKind.Filters => composition.Filters.List(),
            ExecutionKind.FiltersRemove => composition.Filters.Remove(),
            ExecutionKind.Status => composition.Status.Run(),
            ExecutionKind.Offsets => composition.Offsets.Run(plan.SymbolSearchPath!),
            ExecutionKind.Setup => await RunSetupAsync(composition, plan, stopToken),
            ExecutionKind.Uninstall => await RunUninstallAsync(composition, plan, stopToken),
            ExecutionKind.SetToken => RunSetToken(composition, plan),
            ExecutionKind.CleanData => RunCleanData(composition, plan),
            _ => composition.Commands.Run(plan),
        };
    }

    private async Task<int> RunSetupAsync(AgentComposition composition, ExecutionPlan plan, CancellationToken stopToken)
    {
        var outcome = await composition.Setup.RunAsync(plan.SetupArguments, stopToken);
        Write(outcome.Lines, outcome.ErrorLines);
        return outcome.ExitCode;
    }

    private int RunSetToken(AgentComposition composition, ExecutionPlan plan)
    {
        var outcome = composition.TokenChange.Run(plan.SetupArguments);
        Write(outcome.Lines, outcome.ErrorLines);
        return outcome.ExitCode;
    }

    private int RunCleanData(AgentComposition composition, ExecutionPlan plan)
    {
        var outcome = composition.CleanInstall.Run(plan.SetupArguments);
        Write(outcome.Lines, outcome.ErrorLines);
        return outcome.ExitCode;
    }

    private async Task<int> RunUninstallAsync(AgentComposition composition, ExecutionPlan plan, CancellationToken stopToken)
    {
        var outcome = await composition.Uninstall.RunAsync(plan.UninstallArguments, stopToken);
        Write(outcome.Lines, outcome.ErrorLines);
        return outcome.ExitCode;
    }

    private void Write(IReadOnlyList<string> lines, IReadOnlyList<string> errorLines)
    {
        foreach (var line in lines)
        {
            _console.Output.WriteLine(line);
        }

        foreach (var line in errorLines)
        {
            _console.Error.WriteLine(line);
        }
    }
}
