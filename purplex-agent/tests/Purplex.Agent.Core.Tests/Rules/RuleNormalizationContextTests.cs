using System.Globalization;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Rules;

public sealed class RuleNormalizationContextTests
{
    // Scenario: RULE-001/S-48 기본 시각은 UTC Unix 초(내림)로 넘긴다
    [Theory]
    [Trait("Scenario", "RULE-001/S-48")]
    [InlineData("2026-11-04T09:00:00.999+09:00", 1793750400L)]
    [InlineData("1970-01-01T00:00:00Z", 0L)]
    [InlineData("1969-12-31T23:59:59.5Z", -1L)]
    [InlineData("0001-01-01T00:00:00Z", -62135596800L)]
    [InlineData("9999-12-31T23:59:59.9999999Z", 253402300799L)]
    public void DefaultUpdatedAtUnixSeconds_DropsFractionTowardThePast(string time, long seconds)
    {
        var parsed = DateTimeOffset.Parse(time, CultureInfo.InvariantCulture);
        var context = new RuleNormalizationContext(parsed, new Dictionary<string, string>());

        Assert.Equal(seconds, context.DefaultUpdatedAtUnixSeconds);
    }
}
