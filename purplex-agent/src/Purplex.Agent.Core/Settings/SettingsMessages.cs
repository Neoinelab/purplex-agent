namespace Purplex.Agent.Core.Settings;

/// <summary>설정 오류 문구의 기준. 설정 키와 PURPLEX_PROFILE이 같은 형식을 쓴다.</summary>
public static class SettingsMessages
{
    /// <summary>name은 "Agent:LogLevel"이나 "PURPLEX_PROFILE" 같은 전체 이름, value는 받은 그대로의 값이다.</summary>
    public static string Invalid(string name, string value, string allowed) =>
        $"설정 오류: {name} 값 '{value}'이(가) 올바르지 않습니다 (허용: {allowed})";
}
