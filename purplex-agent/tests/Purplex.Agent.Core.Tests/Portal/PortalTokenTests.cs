using System.Globalization;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>풀어낸 글자에서 토큰을 고르는 규칙과 토큰 값 숨김(PORTAL-001 BR-8·BR-10).</summary>
public sealed class PortalTokenTests
{
    // Scenario: PORTAL-001/S-08 풀어낸 글자에서 토큰을 고른다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-08")]
    [InlineData("tok-9f3a", "tok-9f3a")]
    [InlineData("  tok-9f3a \r\n", "tok-9f3a")]
    [InlineData("", null)]
    [InlineData(" \t ", null)]
    [InlineData("tok 9f3a", null)]
    [InlineData("tok\u0007abc", null)]
    [InlineData("tok\tabc", null)]
    public void Parse_DecryptedText_PicksTokenOrRejectsFormat(string decrypted, string? expected)
    {
        var token = PortalTokenParser.Parse(decrypted);

        Assert.Equal(expected, token?.Reveal());
    }

    // Scenario: PORTAL-001/S-11 토큰을 담은 값을 글자로 바꾸면 숨김이 나온다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-11")]
    public void ToText_TokenValue_ShowsHiddenMarkerInEveryConversion()
    {
        var token = PortalTokenParser.Parse(PortalSamples.TokenText)!;

        var viaToString = token.ToString();
        var viaInterpolation = $"{token}";
        var viaFormat = string.Format(CultureInfo.InvariantCulture, "{0}", token);

        Assert.Equal("(숨김)", viaToString);
        Assert.Equal("(숨김)", viaInterpolation);
        Assert.Equal("(숨김)", viaFormat);
        Assert.DoesNotContain(PortalSamples.TokenText, viaToString + viaInterpolation + viaFormat, StringComparison.Ordinal);
    }
}
