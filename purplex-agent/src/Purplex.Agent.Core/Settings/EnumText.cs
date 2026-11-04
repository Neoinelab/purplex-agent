namespace Purplex.Agent.Core.Settings;

/// <summary>열거형 이름을 설정 값으로 읽는다. 숫자 문자열이 값으로 통과하지 않도록 이름만 비교한다.</summary>
internal static class EnumText
{
    public static bool TryParse<T>(string text, out T value)
        where T : struct, Enum
    {
        foreach (var name in Enum.GetNames<T>())
        {
            if (string.Equals(name, text, StringComparison.OrdinalIgnoreCase))
            {
                value = Enum.Parse<T>(name);
                return true;
            }
        }

        value = default;
        return false;
    }

    public static string Allowed<T>()
        where T : struct, Enum => string.Join(", ", Enum.GetNames<T>());
}
