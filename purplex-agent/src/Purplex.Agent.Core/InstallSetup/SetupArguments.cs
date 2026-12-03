namespace Purplex.Agent.Core.InstallSetup;

/// <summary>이름=값 인수를 이름별 값으로 나눈다(BR-6·BR-7·BR-12). 사용 오류는 처음 만난 하나만 알린다.</summary>
internal sealed record SetupArguments(IReadOnlyDictionary<string, string>? Values, string? UsageLine)
{
    // 앞 인수가 따옴표·역슬래시로 끝나면 토큰이 다른 인수에 합쳐질 수 있어 값은 싣지 않고 위치만 알린다.
    private const string Invalid = "사용 오류: ";
    private const string InvalidSuffix = "번째 인수의 형식이 올바르지 않습니다";
    private const string Missing = "setup 인수가 없습니다: ";

    public static SetupArguments Split(IReadOnlyList<string> arguments)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < arguments.Count; index++)
        {
            if (!TryAdd(values, arguments[index]))
            {
                return new SetupArguments(null, $"{Invalid}{index + 1}{InvalidSuffix}");
            }
        }

        var missing = SetupPropertyNames.All.FirstOrDefault(name => !values.ContainsKey(name));
        return missing is null ? new SetupArguments(values, null) : new SetupArguments(null, Missing + missing);
    }

    // MSI가 값을 큰따옴표로 감싸 넘기므로 따옴표나 끝 역슬래시가 있으면 인수 경계가 어긋난다.
    private static bool TryAdd(Dictionary<string, string> values, string argument)
    {
        var separator = argument.IndexOf('=', StringComparison.Ordinal);
        if (separator < 0)
        {
            return false;
        }

        var name = argument[..separator];
        var value = argument[(separator + 1)..];
        var known = SetupPropertyNames.All.Contains(name);
        var splitsOnWindows = value.Contains('"', StringComparison.Ordinal) || value.EndsWith('\\');
        return known && !splitsOnWindows && values.TryAdd(name, value);
    }
}
