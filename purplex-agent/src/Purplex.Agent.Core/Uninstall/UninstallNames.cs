namespace Purplex.Agent.Core.Uninstall;

/// <summary>데이터 폴더에서 제거가 쓰는 파일 이름.</summary>
public static class UninstallFileNames
{
    public const string Marker = "uninstall-pending.flag";
    public const string Log = "uninstall.log";
}

/// <summary>INS-003 BR-14 표의 단계 이름.</summary>
internal static class UninstallStepNames
{
    public const string ServiceStop = "서비스 멈춤 확인";
    public const string Marker = "제거 표시 파일";
    public const string LdapUnload = "LDAP DLL 빼기";
    public const string PlatformFilters = "Windows 필터 지우기";
    public const string PortalToken = "포털 토큰 지우기";
    public const string Data = "데이터 정리";
    public const string InstallSettings = "설치 입력값 지우기";
    public const string EventSource = "이벤트 로그 원본 지우기";
}
