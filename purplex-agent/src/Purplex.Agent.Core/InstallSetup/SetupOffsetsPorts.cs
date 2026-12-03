namespace Purplex.Agent.Core.InstallSetup;

/// <summary><c>offsets</c> 명령의 표준 출력 줄과 종료 코드다. 0이 아니면 첫 줄의 <c>offsets-error: </c> 뒤가 원인이다.</summary>
public sealed record SetupOffsetsResult(IReadOnlyList<string> Lines, int ExitCode);

/// <summary>함수 주소 계산 포트. 구현은 Service의 offsets 명령 계산을 재사용한다.</summary>
public interface ISetupOffsets
{
    Task<SetupOffsetsResult> RunAsync(CancellationToken cancellationToken);
}
