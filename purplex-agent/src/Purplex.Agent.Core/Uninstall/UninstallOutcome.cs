namespace Purplex.Agent.Core.Uninstall;

/// <summary>uninstall 실행 결과. Lines는 표준 출력, ErrorLines는 표준 오류에 쓴다.</summary>
public sealed record UninstallOutcome(int ExitCode, IReadOnlyList<string> Lines, IReadOnlyList<string> ErrorLines)
{
    private const int UsageErrorCode = 2;

    public static UninstallOutcome UsageError(string line) => new(UsageErrorCode, [], [line]);
}
