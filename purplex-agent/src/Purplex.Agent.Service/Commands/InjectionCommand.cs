using Purplex.Agent.Core.Probing;
using Purplex.Agent.Service.Bootstrap;

namespace Purplex.Agent.Service.Commands;

/// <summary><c>injection</c> 하위 명령. 한 번 조사해 결과를 표준 출력에 쓰고 언제나 0으로 끝낸다(RPC-002 BR-28~31).</summary>
public sealed class InjectionCommand
{
    private readonly ConsoleStreams _console;
    private readonly IProcessInfoPort _processes;

    public InjectionCommand(ConsoleStreams console, IProcessInfoPort processes)
    {
        _console = console;
        _processes = processes;
    }

    public int Run()
    {
        var target = ScanTarget.ForCommand(Environment.ProcessId, Environment.ProcessPath);
        var result = new InjectionScanner(_processes, target).Scan(CancellationToken.None);
        _console.Output.Write(InjectionOutputText.Format(result));
        return 0;
    }
}
