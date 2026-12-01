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
        "        purplex-agent injection",
        "        purplex-agent filters [remove]",
        "        purplex-agent status",
        "        purplex-agent offsets [<심볼 경로>]",
        string.Empty,
        "  validate <파일>   규칙 문서를 검증합니다 (통과 0, 거부 1, 읽기 실패·잘못된 사용 2, DLL 오류 3)",
        "  injection       RPC 프로세스의 DLL 주입 현황을 출력합니다 (언제나 0)",
        "  filters         이 에이전트가 만든 Windows 내장 RPC 필터를 출력합니다 (성공 0, 필터 엔진 오류 4)",
        "  filters remove  이 에이전트가 만든 Windows 내장 RPC 필터를 모두 지웁니다 (성공 0, 필터 엔진 오류 4)",
        "  status          서비스가 마지막으로 쓴 상태를 출력합니다 (running 0, fail·off·오래됨 1, 상태 파일 문제·잘못된 사용 2)",
        "  offsets [<심볼 경로>]  이 서버의 ntdsai.dll에서 함수 위치를 계산해 출력합니다 (성공 0, 실패 1, 잘못된 사용 2)",
        "  --<키>=<값>       서비스(호스트) 실행의 설정 값입니다 (예: --Agent:LogLevel=Debug)",
    ];
}
