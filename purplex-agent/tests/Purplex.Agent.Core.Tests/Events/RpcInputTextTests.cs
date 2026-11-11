using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>
/// 줄에서 온 글자를 다듬는 순수 함수(RPC-001 BR-67). 계약(Core.Logging): <c>public static class RpcInputText</c>의 <c>static string Tidy(string)</c>.
/// </summary>
public sealed class RpcInputTextTests
{
    private const string Ellipsis = "…";

    public static TheoryData<string, string> Cases => new()
    {
        { string.Empty, string.Empty },
        { "정상 이유", "정상 이유" },
        { "줄1\n2026-11-10 [INF] 가짜", "줄1\\u000A2026-11-10 [INF] 가짜" },
        { "a\tb", "a\\u0009b" },
        { "a\0b", "a\\u0000b" },
        { "a\u001Fb", "a\\u001Fb" },
        { "a\u007Fb", "a\\u007Fb" },
        { "a\u0080b", "a\u0080b" },
        { @"C:\temp", @"C:\temp" },
        { X(256), X(256) },
        { X(257), X(256) + Ellipsis },
        { X(300), X(256) + Ellipsis },
        { X(255) + "\U00020000z", X(255) + Ellipsis },
        { X(254) + "\U00020000y", X(254) + "\U00020000" + Ellipsis },
        { X(252) + "\ny", X(252) + Ellipsis },
        { X(250) + "\n" + new string('y', 10), X(250) + "\\u000A" + Ellipsis },
        { X(253) + "\\u000Ay", X(253) + "\\u0" + Ellipsis },
    };

    private static string X(int count) => new('x', count);

    // Scenario: RPC-001/S-71 줄에서 온 글자는 제어 문자를 바꾸고 256 코드 단위로 줄인다
    [Theory]
    [Trait("Scenario", "RPC-001/S-71")]
    [MemberData(nameof(Cases))]
    public void Tidy_ReceivedText_ReplacesControlCharactersAndCutsAtTwoHundredFiftySixUnits(string input, string expected)
    {
        var tidy = RpcInputText.Tidy(input);

        Assert.Equal(expected, tidy);
    }
}
