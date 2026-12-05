namespace Purplex.Agent.Core.InstallSetup;

/// <summary>
/// 설치 입력값을 기억하는 곳(INS-003 BR-39~BR-44). 키가 없으면 읽기는 빈 표이고, 없는 이름·키를 지우는 것은 성공이다.
/// 그 밖의 실패는 예외로 알린다. 구현은 Infrastructure다.
/// </summary>
public interface IInstallSettingsStore
{
    IReadOnlyDictionary<string, string> Read();

    void Write(string name, string value);

    void Delete(string name);

    void DeleteKey();
}

/// <summary>서비스의 환경 값을 통째로 바꾼다(INS-003 BR-45). 실패는 예외로 알린다. 구현은 Infrastructure다.</summary>
public interface IServiceEnvironment
{
    void Replace(IReadOnlyList<string> entries);
}
