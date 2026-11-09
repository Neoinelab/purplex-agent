using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Offsets;

namespace Purplex.Agent.Service.Runtime;

/// <summary>함수 위치 계산기에 설정의 심볼 경로를 건네 함수 위치 포트로 만든다.</summary>
public sealed class SymbolOffsetsSource : IHookOffsetsSource
{
    private readonly FunctionOffsetCalculator _calculator;
    private readonly string _symbolSearchPath;

    public SymbolOffsetsSource(FunctionOffsetCalculator calculator, string symbolSearchPath)
    {
        _calculator = calculator;
        _symbolSearchPath = symbolSearchPath;
    }

    public HookOffsets? Find() => _calculator.Calculate(_symbolSearchPath);
}
