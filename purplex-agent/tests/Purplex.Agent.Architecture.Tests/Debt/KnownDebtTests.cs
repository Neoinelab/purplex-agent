using Purplex.Agent.Architecture.Tests.Inspection;

namespace Purplex.Agent.Architecture.Tests.Debt;

public sealed class KnownDebtTests
{
    // Scenario: HAR-001/S-34 KnownDebt는 부채 0에서 시작하고 늘어날 수 없다
    [Fact]
    [Trait("Scenario", "HAR-001/S-34")]
    public void Total_AllTwelveLists_IsZero()
    {
        var total = DesignRules.Catalog.Sum(rule => DebtLedger.For(rule.Id).Count);

        Assert.Equal(12, DesignRules.Catalog.Count);
        Assert.Equal("", DebtLedger.TotalReport(total));
    }

    // Scenario: HAR-001/S-34 KnownDebt는 부채 0에서 시작하고 늘어날 수 없다
    [Fact]
    [Trait("Scenario", "HAR-001/S-34")]
    public void TotalReport_NonZero_ExplainsSpecChangeIsNeeded()
    {
        var report = DebtLedger.TotalReport(2);

        Assert.Equal(
            "[KnownDebt] 부채 항목 2건 — HAR-001은 부채 0에서 시작하며 항목을 더하려면 스펙 변경과 사람 승인이 필요합니다",
            report);
    }

    // Scenario: HAR-001/S-34 KnownDebt는 부채 0에서 시작하고 늘어날 수 없다
    [Fact]
    [Trait("Scenario", "HAR-001/S-34")]
    public void For_UnknownRule_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DebtLedger.For("A13"));
    }
}
