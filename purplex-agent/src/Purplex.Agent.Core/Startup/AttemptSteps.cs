namespace Purplex.Agent.Core.Startup;

/// <summary>주입 시도의 실패 단계 이름(BR-40). 글자가 사유와 로그에 그대로 나간다.</summary>
public static class AttemptSteps
{
    public const string ReadBuild = "ntdsai 빌드 읽기";
    public const string CompareBuild = "ntdsai 빌드 비교";
    public const string ReadModules = "모듈 목록 읽기";
    public const string OpenTarget = "대상 열기";
    public const string CheckIdentity = "프로세스 생성 시각 확인";
    public const string Allocate = "메모리 할당";
    public const string WritePath = "경로 쓰기";
    public const string GetAddress = "함수 주소 얻기";
    public const string CreateThread = "스레드 만들기";
    public const string WaitThread = "스레드 대기";
    public const string CheckModule = "모듈 확인";

    /// <summary>DLL이 대상에 들어가지 않았다고 확신할 수 있는 단계인가(BR-48). 스레드 대기와 모듈 목록 읽기는 결과를 알 수 없다.</summary>
    public static bool IsCertainFailure(string step) =>
        step is ReadBuild or CompareBuild or OpenTarget or CheckIdentity or Allocate or WritePath or GetAddress or CreateThread or CheckModule;
}
