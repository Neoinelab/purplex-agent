using System.Globalization;
using System.Text;

namespace Purplex.Agent.Core.Logging;

/// <summary>
/// 파이프 줄에서 온 글자를 로그·상태 사유에 넣기 전에 다듬는다(RPC-001 BR-67).
/// 제어 문자가 든 글자가 로그에 가짜 줄을 만들거나 상태 응답을 키우지 못하게 한다.
/// </summary>
public static class RpcInputText
{
    private const int MaxUnits = 256;
    private const char Ellipsis = (char)0x2026;
    private const char Backslash = (char)92;

    /// <summary>제어 문자는 <c>\uXXXX</c>로 바꾸고 256 코드 단위를 넘으면 자른 뒤 …를 붙인다. 짝·바꾼 글자 가운데서는 자르지 않는다.</summary>
    public static string Tidy(string text)
    {
        var result = new StringBuilder(Math.Min(text.Length, MaxUnits) + 1);
        var index = 0;
        while (index < text.Length)
        {
            var token = TokenAt(text, index);
            if (result.Length + token.Length > MaxUnits)
            {
                return result.Append(Ellipsis).ToString();
            }

            result.Append(token);
            index += char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]) ? 2 : 1;
        }

        return result.ToString();
    }

    private static string TokenAt(string text, int index)
    {
        var current = text[index];
        if (current < ' ' || current == '\u007F')
        {
            return string.Concat(Backslash.ToString(), "u", ((int)current).ToString("X4", CultureInfo.InvariantCulture));
        }

        if (char.IsHighSurrogate(current) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
        {
            return text.Substring(index, 2);
        }

        return current.ToString();
    }
}
