using System.CodeDom.Compiler;
using System.Text.RegularExpressions;

// S-09 표본: 컴파일러·도구가 만든 타입·멤버가 A4·A8에 걸리지 않는지 확인하려고 일부러 그런 코드를 만든다.
namespace Purplex.Agent.Architecture.Tests.Samples.Generated;

/// <summary>정적 람다 캐시(<c>&lt;&gt;c</c>의 가변 정적 필드)를 만든다.</summary>
internal static class StaticLambdaUser
{
    public static int Twice(int value)
    {
        Func<int, int> doubler = static x => x * 2;
        return doubler(value);
    }
}

/// <summary>상태 기계와 클로저에 공개 가변 대리자 필드를 만든다.</summary>
internal static class AsyncCallbackUser
{
    public static async Task RunAsync(Action callback)
    {
        await Task.Yield();
        callback();
    }

    public static Func<int> Capture(Action callback)
    {
        return () =>
        {
            callback();
            return 1;
        };
    }
}

/// <summary>도구 생성 타입: 사용자가 쓴 코드였다면 A4·A8 위반이다.</summary>
[GeneratedCode("purplex-sample-generator", "1.0")]
internal sealed class ToolEmitted
{
#pragma warning disable CA2211 // 도구 생성 코드를 흉내 내려고 공개 가변 정적 필드를 둔다.
    public static int Counter;
#pragma warning restore CA2211

    public Action? OnTick { get; set; }

    public static int Bump() => ++Counter;
}

/// <summary>정규식 소스 생성기가 System.Text.RegularExpressions.Generated에 타입을 만든다.</summary>
internal static partial class RegexUser
{
    [GeneratedRegex("^[0-9]+$")]
    private static partial Regex Digits();

    public static bool IsNumber(string text) => Digits().IsMatch(text);
}
