namespace Purplex.Agent.Service.Commands;

/// <summary>도움말 문구. 이 단계에 있는 명령만 적는다(BR-17).</summary>
internal static class HelpText
{
    public const string ValidateUsageLine = "사용법: purplex-agent validate <파일>";

    public static IReadOnlyList<string> Lines { get; } =
    [
        ValidateUsageLine,
        "        purplex-agent [--<키>=<값> ...]",
        "        purplex-agent --help",
        string.Empty,
        "  validate <파일>   규칙 문서를 검증합니다 (통과 0, 거부 1, 읽기 실패·잘못된 사용 2, DLL 오류 3)",
        "  --<키>=<값>       서비스(호스트) 실행의 설정 값입니다 (예: --Agent:LogLevel=Debug)",
    ];
}
