namespace Purplex.Agent.TestEnvironment;

/// <summary>tools/run-integration-tests.ps1이 환경 변수로 넘긴 설정 값을 읽습니다.</summary>
public static class IntegrationValues
{
    private const string VariablePrefix = "PURPLEX_IT_";
    private const string SkipMarker = "[integration-skip] ";

    /// <summary>값을 돌려줍니다. 값이 없으면 스크립트가 그 케이스를 건너뜀으로 분류하는 예외를 던집니다.</summary>
    public static string Require(string valueName)
    {
        ArgumentNullException.ThrowIfNull(valueName);
        var variable = VariablePrefix + valueName.Replace('.', '_').ToUpperInvariant();
        var value = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrEmpty(value))
        {
            throw new InvalidOperationException($"{SkipMarker}설정 값이 없습니다: {valueName} ({variable})");
        }

        return value;
    }
}
