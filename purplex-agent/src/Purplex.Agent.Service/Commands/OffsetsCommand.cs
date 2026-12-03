using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Logging;

namespace Purplex.Agent.Service.Commands;

/// <summary>
/// <c>offsets</c> 하위 명령. ntdsai.dll에서 함수 위치를 계산해 표준 출력에만 쓴다(HEALTH-001 BR-38~BR-43).
/// 로그 파일을 만들지 않으려고 계산기에는 조용한 로그를 준다. 주입과 공유 메모리는 건드리지 않는다.
/// </summary>
public sealed class OffsetsCommand
{
    private readonly ConsoleStreams _console;
    private readonly INtdsaiFile _file;
    private readonly ISymbolSource _symbols;

    public OffsetsCommand(ConsoleStreams console, INtdsaiFile file, ISymbolSource symbols)
    {
        _console = console;
        _file = file;
        _symbols = symbols;
    }

    /// <summary>표준 출력에 쓰지 않고 줄과 종료 코드만 계산한다. setup의 함수 주소 계산 단계가 같은 계산을 재사용한다.</summary>
    public OffsetsOutputResult Compute(string symbolSearchPath) =>
        OffsetsOutput.Render(new FunctionOffsetCalculator(_file, _symbols, QuietAgentLog.Instance).Inspect(symbolSearchPath));

    public int Run(string symbolSearchPath)
    {
        var output = Compute(symbolSearchPath);
        foreach (var line in output.Lines)
        {
            _console.Output.WriteLine(line);
        }

        return output.ExitCode;
    }
}
