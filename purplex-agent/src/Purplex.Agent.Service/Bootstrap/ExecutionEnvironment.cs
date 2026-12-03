namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// 프로세스 환경 중 에이전트가 읽는 것. 테스트가 프로세스 전역 상태를 바꾸지 않고 대체할 수 있도록 값으로 받는다.
/// 환경 변수는 전체 사본이며 PURPLEX_ 접두어 걸러내기는 설정 계층이 한다.
/// </summary>
public sealed record ExecutionEnvironment
{
    public required IReadOnlyDictionary<string, string> EnvironmentVariables { get; init; }

    public required string ApplicationDirectory { get; init; }

    public required string MachineName { get; init; }

    public required string ProgramDataDirectory { get; init; }

    /// <summary>Windows 서비스로 실행 중인지. 콘솔 실행과 명령 실행은 거짓이다(LDAP-002 BR-1).</summary>
    public bool IsService { get; init; }

    /// <summary>프로세스 계정 이름. LocalSystem이면 SYSTEM이다(LDAP-002 BR-1).</summary>
    public string AccountName { get; init; } = string.Empty;

    /// <summary>setup이 권한을 거는 심볼 캐시 폴더. 기본 심볼 검색 경로의 캐시와 같은 곳이다(INS-002 BR-35).</summary>
    public string SymbolCacheDirectory { get; init; } = @"C:\Symbols";
}
