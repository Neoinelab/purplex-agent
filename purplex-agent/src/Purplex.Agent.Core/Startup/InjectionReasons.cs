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
        // 대상을 열기 전 접근 거부만 RunAsPPL 서버일 수 있다. 스레드 뒤 읽기 오류는 결과를 모르므로 붙이지 않는다(NFR-05).
        var beforeOpen = last.Step is AttemptSteps.OpenTarget or AttemptSteps.ReadBuild || (last.Step == AttemptSteps.ReadModules && last.IsCertainFailure);
        var ppl = beforeOpen && last.ErrorCode == 5 ? ", RunAsPPL 확인 필요" : string.Empty;
        var reboot = last.Step == AttemptSteps.CompareBuild ? ", 서버 재부팅 필요" : string.Empty;
        return text + ppl + reboot + ")";
    }

    public const string ProtectedTarget = "LSASS가 보호 프로세스라 주입을 건너뛰었습니다 (RunAsPPL 확인 필요)";
    public const string ProtectedWarning = "LSASS가 보호 프로세스로 실행 중이라 DLL을 주입하지 않습니다. 서버의 RunAsPPL 설정을 확인하세요";

    public static string ProtectionUnknownWarning(int errorCode) =>
        string.Create(CultureInfo.InvariantCulture, $"LSASS의 보호 여부를 읽지 못했습니다 (오류 {errorCode}). 주입을 시도합니다");

    public static string Released(string reason) => $"DLL이 보호를 해제했습니다 ({reason})";
}
