namespace Purplex.Agent.Service.Tests.Support;

/// <summary>spec.md 4.4절의 로그(L)와 상태 사유(R) 문구를 시험이 글자로 만든 것. 구현의 상수를 빌려 쓰지 않는다.</summary>
public static class PlatformFilterTexts
{
    public static string Applied(int rules, int decisions, int audits, string hash) =>
        $"Windows 내장 RPC 필터를 적용했습니다 (규칙 {rules}개, 판정 필터 {decisions}개, 기록 필터 {audits}개, 해시 {hash})";

    public static string Cleared(string cause, int decisions, int audits) =>
        $"Windows 내장 RPC 필터를 모두 지웠습니다 ({cause}, 판정 필터 {decisions}개, 기록 필터 {audits}개)";

    public static string OpnumSkipped(string name) => $"Windows가 opnum 조건을 받지 않아 규칙을 만들지 않았습니다: {name}";

    public static string ApplyFailed(string step, string code) =>
        $"Windows 내장 RPC 필터를 적용하지 못해 이전 필터를 유지합니다 ({step}, 오류 {code})";

    public const string AuditOff = "감사 정책 RPC Events가 꺼져 있어 Windows 내장 RPC 필터의 기록이 보안 로그에 남지 않습니다";

    public static string AuditUnreadable(string code) => $"감사 정책 RPC Events를 읽지 못했습니다 (오류 {code})";

    public const string UnreadablePrefix = "Windows 내장 RPC 필터 파일을 읽지 못해 이전 필터를 유지합니다: ";

    public static string Invalid(string error) => $"Windows 내장 RPC 필터 파일이 올바르지 않아 이전 필터를 유지합니다: {error}";

    public const string ReasonUnreadable = "RPC platform filters not applied: 파일을 읽지 못해 이전 필터를 유지합니다";

    public static string ReasonInvalid(string error) => $"RPC platform filters not applied: 파일이 올바르지 않아 이전 필터를 유지합니다 ({error})";

    public static string ReasonApplyFailed(string code) => $"RPC platform filters not applied: Windows 필터 등록에 실패해 이전 필터를 유지합니다 (오류 {code})";

    public static string ReasonPartial(int count, string list) => $"RPC platform filters partially applied: 규칙 {count}개를 만들지 않았습니다 ({list})";
}
