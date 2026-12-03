using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Service.Commands;

/// <summary>setup의 함수 주소 계산 포트 구현. 인수 없는 <c>offsets</c> 명령과 같은 계산을 쓰되 콘솔에는 쓰지 않는다(INS-002 BR-38).</summary>
public sealed class CommandSetupOffsets : ISetupOffsets
{
    private readonly OffsetsCommand _command;

    public CommandSetupOffsets(OffsetsCommand command)
    {
        _command = command;
    }

    public Task<SetupOffsetsResult> RunAsync(CancellationToken cancellationToken)
    {
        // 심볼 조회는 동기 호출이라 스레드 풀로 넘겨 러너의 120초 상한이 기다리기만 하게 한다.
        return Task.Run(
            () =>
            {
                var result = _command.Compute(AgentSettingDefaults.SymbolSearchPath);
                return new SetupOffsetsResult(result.Lines, result.ExitCode);
            },
            cancellationToken);
    }
}
