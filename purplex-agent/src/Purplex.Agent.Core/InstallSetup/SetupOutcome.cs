namespace Purplex.Agent.Core.InstallSetup;

/// <summary>setup 실행 결과. Lines는 기록 파일과 표준 출력, ErrorLines는 표준 오류에 쓴다.</summary>
public sealed record SetupOutcome(int ExitCode, IReadOnlyList<string> Lines, IReadOnlyList<string> ErrorLines)
{
    public static SetupOutcome UsageError(IReadOnlyList<string> errorLines) =>
        new(SetupPlan.UsageErrorCode, [], errorLines);
}
