using Purplex.Agent.Core.Commands;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Hosting;

namespace Purplex.Agent.Service;

/// <summary>인수에 따라 호스트 실행과 명령 실행을 나눈다. 환경과 콘솔을 주입받아 프로세스 전역을 건드리지 않는다.</summary>
public sealed class AgentProgram
{
    private readonly ExecutionEnvironment _environment;
    private readonly ConsoleStreams _console;
    private readonly HostStartSignal _signal = new();

    public AgentProgram(ExecutionEnvironment environment, ConsoleStreams console)
    {
        _environment = environment;
        _console = console;
    }

    /// <summary>호스트 실행에서 시작 로그를 쓴 뒤 완료된다. 설정 오류로 끝나면 완료되지 않는다.</summary>
    public Task Started => _signal.Started;

    public async Task<int> RunAsync(IReadOnlyList<string> arguments, CancellationToken stopToken)
    {
        var plan = CommandLineInterpreter.Interpret(arguments);
        await using var composition = AgentComposition.Create(_environment, _console, _signal);

        return plan.Kind == ExecutionKind.Host
            ? await composition.Host.RunAsync(plan.SettingsArguments, stopToken)
            : composition.Commands.Run(plan);
    }
}
