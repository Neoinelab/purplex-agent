namespace Purplex.Agent.Core.InstallSetup;

/// <summary>BR-42 표의 단계 이름. 계획과 기록 줄이 같은 글자를 쓴다.</summary>
public static class SetupStepNames
{
    public const string DataFolder = "데이터 폴더";
    public const string OverrideFile = "설정 덮어쓰기 파일";
    public const string PortalToken = "포털 토큰";
    public const string RuleFiles = "빈 규칙 파일";
    public const string CertificateFolder = "인증서 폴더";
    public const string SymbolCache = "심볼 캐시 폴더";
    public const string OffsetExtraction = "함수 주소 계산";

    public static IReadOnlyList<string> For(bool withOffsets)
    {
        string[] fixedSteps = [OverrideFile, PortalToken, RuleFiles, CertificateFolder, SymbolCache];
        return withOffsets ? [.. fixedSteps, OffsetExtraction] : fixedSteps;
    }
}
