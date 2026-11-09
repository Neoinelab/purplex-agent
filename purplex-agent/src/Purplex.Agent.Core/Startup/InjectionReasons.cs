using System.Globalization;

namespace Purplex.Agent.Core.Startup;

/// <summary>주입 관련 상태 사유 문구(4.3절). 글자가 상태 응답에 그대로 나간다.</summary>
public static class InjectionReasons
{
    public const string Prefix = "DLL not injected into LSASS: ";
    public const string OffsetsFailure = "함수 위치를 구하지 못했습니다";
    public const string ReportTimeout = "protection_added 시간 초과 (30초)";

    public static string PreparationFailed(IReadOnlyList<string> stages) =>
        $"주입 준비 실패 ({string.Join(", ", stages)})";

    public static string TargetUnknown(int candidates) =>
        string.Create(CultureInfo.InvariantCulture, $"주입 대상을 정하지 못했습니다 (후보 {candidates}개)");

    public static string DllMissing(string path) => $"주입할 DLL 파일이 없습니다 ({path})";

    public static string CrashLoop(int consecutiveStarts, string markerPath) =>
        string.Create(CultureInfo.InvariantCulture, $"크래시 반복이 의심되어 주입을 건너뛰었습니다 (연속 시작 {consecutiveStarts}번, 표시 파일 {markerPath})");

    public static string MarkerCorrupt(string markerPath) => $"크래시 방지 표시 파일이 손상되었습니다 ({markerPath})";

    public static string MarkerWriteFailed(string reason) => $"크래시 방지 표시를 쓰지 못했습니다 ({reason})";

    public static string InjectionFailed(AttemptResult last)
    {
        ArgumentNullException.ThrowIfNull(last);
        var text = string.Create(CultureInfo.InvariantCulture, $"주입 실패 (단계 {last.Step}, 오류 {last.ErrorCode}");
        // 접근 거부로 대상을 열지 못하면 RunAsPPL 서버일 수 있다(NFR-05).
        var ppl = last.Step == AttemptSteps.OpenTarget && last.ErrorCode == 5 ? ", RunAsPPL 확인 필요" : string.Empty;
        return text + ppl + ")";
    }

    public static string Released(string reason) => $"DLL이 보호를 해제했습니다 ({reason})";

    public static string StartPathError(string exceptionType) => $"시작 경로 오류 ({exceptionType})";
}
