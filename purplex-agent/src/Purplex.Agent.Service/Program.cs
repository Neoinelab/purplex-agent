using System.Text;
using Purplex.Agent.Service.Bootstrap;

namespace Purplex.Agent.Service;

/// <summary>프로세스 진입점. 실제 표준 출력·오류와 Ctrl+C를 AgentProgram에 연결하는 일만 한다.</summary>
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var console = new ConsoleStreams { Output = Utf8Writer(Console.OpenStandardOutput()), Error = Utf8Writer(Console.OpenStandardError()) };
        var program = new AgentProgram(ProcessEnvironment.Capture(), console);

        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            stop.Cancel();
        };

        return await program.RunAsync(args, stop.Token);
    }

    private static StreamWriter Utf8Writer(Stream stream) => new(stream, new UTF8Encoding(false)) { AutoFlush = true };
}
