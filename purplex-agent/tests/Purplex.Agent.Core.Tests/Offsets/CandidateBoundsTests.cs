using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Offsets;

public sealed class CandidateBoundsTests
{
    [Theory]
    [Trait("Scenario", "LDAP-002/S-09")]
    [InlineData(false)]
    [InlineData(true)]
    public void Calculate_TwoCandidates_RejectsDifferentPositions(bool samePosition)
    {
        var candidates = OffsetCandidates.ByKey["getUserSIDFromCurrentToken"];
        var exports = OffsetCandidates.ExportsExcept([]);
        exports[candidates[0]] = 0x1010;
        exports[candidates[1]] = samePosition ? 0x1010u : 0x1020u;
        var calculator = new FunctionOffsetCalculator(FakeNtdsaiFile.Containing(TestPe.Build(exports)), new FakeSymbols(), new ListAgentLog());

        var result = calculator.Calculate("cache");

        Assert.Equal(samePosition, result is not null);
    }

    [Theory]
    [Trait("Scenario", "LDAP-002/S-10")]
    [InlineData(0u)]
    [InlineData(0x8000u)]
    [InlineData(0x6000u)]
    public void Calculate_PositionOutsideExecutableImage_ReturnsNoOffsets(uint position)
    {
        var exports = OffsetCandidates.ExportsExcept([]);
        exports[OffsetCandidates.ByKey["addRequest"][0]] = position;
        var calculator = new FunctionOffsetCalculator(FakeNtdsaiFile.Containing(TestPe.Build(exports)), new FakeSymbols(), new ListAgentLog());

        var result = calculator.Calculate("cache");

        Assert.Null(result);
    }
}
