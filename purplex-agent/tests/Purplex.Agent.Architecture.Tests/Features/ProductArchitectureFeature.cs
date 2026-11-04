using Purplex.Agent.Architecture.Tests.Debt;
using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Products;

namespace Purplex.Agent.Architecture.Tests.Features;

/// <summary>Feature: Phase 0 에이전트 제품 어셈블리는 부채 0으로 설계 규칙 A1~A12를 모두 지킨다. 대체: 없음(빌드된 실제 어셈블리)</summary>
public sealed class ProductArchitectureFeature
{
    // Scenario: HAR-001/S-33 실제 제품 어셈블리는 규칙에 새 위반도 해소된 부채도 없다
    [Theory]
    [Trait("Scenario", "HAR-001/S-33")]
    [InlineData("A1")]
    [InlineData("A2")]
    [InlineData("A3")]
    [InlineData("A4")]
    [InlineData("A5")]
    [InlineData("A6")]
    [InlineData("A7")]
    [InlineData("A8")]
    [InlineData("A9")]
    [InlineData("A10")]
    [InlineData("A11")]
    [InlineData("A12")]
    public void ProductAssemblies_HaveNoNewViolationOrResolvedDebt(string ruleId)
    {
        // Given
        var products = GivenProductAssembliesBesideThisTestRun();
        // When
        var report = WhenRuleIsComparedWithKnownDebt(products, ruleId);
        // Then
        ThenReportIsEmpty(report);
    }

    private static ProductInspection GivenProductAssembliesBesideThisTestRun() =>
        ProductInspection.Open(AppContext.BaseDirectory);

    private static string WhenRuleIsComparedWithKnownDebt(ProductInspection products, string ruleId) =>
        DebtComparison.Report(DesignRules.Get(ruleId), ProductRuleCatalog.Check(ruleId, products), DebtLedger.For(ruleId));

    private static void ThenReportIsEmpty(string report)
    {
        // BR-43: 실패 메시지는 BR-7 형식 그대로여야 fault-injection이 규칙 머리로 잡는다.
        if (report.Length > 0)
        {
            Assert.Fail(report);
        }
    }
}
