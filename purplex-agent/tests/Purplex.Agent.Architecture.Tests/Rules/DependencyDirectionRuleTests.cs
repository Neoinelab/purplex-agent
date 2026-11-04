using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Products;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class DependencyDirectionRuleTests
{
    private static readonly ProductProject[] FullLayout =
    [
        new("Purplex.Agent.Core", "Purplex.Agent.Core"),
        new("Purplex.Agent.Infrastructure", "Purplex.Agent.Infrastructure"),
        new("Purplex.Agent.Communication", "Purplex.Agent.Communication"),
        new("Purplex.Agent.Injection", "Purplex.Agent.Injection"),
        new("Purplex.Agent.Service", "purplex-agent"),
    ];

    // Scenario: HAR-001/S-10 허용표대로 참조를 판정한다
    [Theory]
    [Trait("Scenario", "HAR-001/S-10")]
    [InlineData("Purplex.Agent.Infrastructure", "Purplex.Agent.Core", null)]
    [InlineData("purplex-agent", "Purplex.Agent.Infrastructure", null)]
    [InlineData("purplex-agent", "Purplex.Agent.Injection", null)]
    [InlineData("Purplex.Agent.Infrastructure", "Serilog", null)]
    [InlineData("Purplex.Agent.Core", "Purplex.Agent.Infrastructure", "Purplex.Agent.Core -> Purplex.Agent.Infrastructure")]
    [InlineData("Purplex.Agent.Infrastructure", "Purplex.Agent.Communication", "Purplex.Agent.Infrastructure -> Purplex.Agent.Communication")]
    [InlineData("Purplex.Agent.Injection", "purplex-agent", "Purplex.Agent.Injection -> purplex-agent")]
    [InlineData("Purplex.Agent.Core", "Purplex.Agent.Core.Tests", "Purplex.Agent.Core -> Purplex.Agent.Core.Tests")]
    public void Check_SingleReference_FollowsAllowedDirectionTable(string from, string to, string? expected)
    {
        var products = FullLayout.Select(p => new ProductReferences(p, p.AssemblyName == from ? [to] : [])).ToList();

        var violations = DependencyDirectionRule.Check(products);

        Assert.Equal(expected is null ? [] : [expected], Keys.From(violations));
    }

    // Scenario: HAR-001/S-11 역할을 정할 수 없는 제품 어셈블리는 위반이다
    [Fact]
    [Trait("Scenario", "HAR-001/S-11")]
    public void Check_ProjectOutsideRoleTable_IsItselfViolation()
    {
        var telemetry = new ProductProject("Purplex.Agent.Telemetry", "Purplex.Agent.Telemetry");
        List<ProductReferences> products =
        [
            new(FullLayout[0], []),
            new(telemetry, ["Purplex.Agent.Core"]),
        ];

        var violations = DependencyDirectionRule.Check(products);

        Assert.Equal(["Purplex.Agent.Telemetry: 의존 방향 표에 없음"], Keys.From(violations));
    }
}
