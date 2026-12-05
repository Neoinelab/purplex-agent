namespace Purplex.Agent.Core.Uninstall;

public enum UninstallAction
{
    Prepare,
    Cancel,
    Cleanup,
}

/// <summary>해석한 uninstall 요청. <paramref name="KeepData"/>는 cleanup에서만 뜻이 있고 그 밖에는 비어 있다.</summary>
public sealed record UninstallRequest(UninstallAction Action, string KeepData);

/// <summary>해석 결과. 둘 중 하나만 채워진다.</summary>
public sealed record UninstallParseResult(UninstallRequest? Request, string? UsageLine);

/// <summary>uninstall 뒤의 인수 세 모양만 받는다(INS-003 BR-11). 대소문자를 구분한다.</summary>
public static class UninstallArgumentParser
{
    // 잘못 합쳐진 인수에 다른 값이 섞일 수 있어 받은 글자는 싣지 않는다.
    private const string Invalid = "사용 오류: uninstall 인수가 올바르지 않습니다";
    private const string KeepDataPrefix = "KEEP_DATA=";

    public static UninstallParseResult Parse(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var request = arguments.Count switch
        {
            1 when arguments[0] == "prepare" => new UninstallRequest(UninstallAction.Prepare, string.Empty),
            1 when arguments[0] == "cancel" => new UninstallRequest(UninstallAction.Cancel, string.Empty),
            2 when arguments[0] == "cleanup" && arguments[1].StartsWith(KeepDataPrefix, StringComparison.Ordinal) =>
                new UninstallRequest(UninstallAction.Cleanup, arguments[1][KeepDataPrefix.Length..]),
            _ => null,
        };
        return new UninstallParseResult(request, request is null ? Invalid : null);
    }
}
