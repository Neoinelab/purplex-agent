using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Samples.ServiceLocator;
using Purplex.Agent.Architecture.Tests.Samples.ServiceLocator.Bootstrap;
using Purplex.Agent.Architecture.Tests.Samples.ServiceLocator.Bootstrap.Hosting;
using Purplex.Agent.Architecture.Tests.Samples.ServiceLocator.BootstrapTools;
using Purplex.Agent.Architecture.Tests.Samples.ServiceLocator.Workers;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class ServiceLocatorRuleTests
{
    private const string SampleRoot = "Purplex.Agent.Architecture.Tests.Samples.ServiceLocator";

    private static readonly CompositionRoot SampleBootstrap =
        new(typeof(ServiceLocatorRuleTests).Assembly, SampleRoot + ".Bootstrap");

    // Scenario: HAR-001/S-15 IServiceProvider를 받는 자리를 잡는다
    [Theory]
    [Trait("Scenario", "HAR-001/S-15")]
    [InlineData(typeof(FieldHolder), "::_services")]
    [InlineData(typeof(PropertyHolder), "::Services")]
    [InlineData(typeof(ConstructorHolder), "::.ctor/services")]
    [InlineData(typeof(MethodHolder), "::Run/provider")]
    public void Check_ServiceProviderInPlace_ReportsThatPlace(Type sample, string suffix)
    {
        var scope = SampleScopes.TypeTree(sample);

        var violations = ServiceLocatorRule.Check(scope, SampleBootstrap);

        Assert.Equal([Keys.Of(sample, suffix)], Keys.From(violations));
    }

    // Scenario: HAR-001/S-16 컴포지션 루트 이름공간과 그 아래만 예외다
    [Theory]
    [Trait("Scenario", "HAR-001/S-16")]
    [InlineData(typeof(RootRegistrar), 0)]
    [InlineData(typeof(HostRegistrar), 0)]
    [InlineData(typeof(ToolRegistrar), 1)]
    [InlineData(typeof(PollingWorker), 1)]
    public void Check_ConstructorOutsideOrInsideBootstrap_OnlyBootstrapTreeIsExempt(Type sample, int expected)
    {
        var scope = SampleScopes.TypeTree(sample);

        var violations = ServiceLocatorRule.Check(scope, SampleBootstrap);

        Assert.Equal(expected, violations.Count);
    }

    // Scenario: HAR-001/S-16 컴포지션 루트 이름공간과 그 아래만 예외다
    [Fact]
    [Trait("Scenario", "HAR-001/S-16")]
    public void Check_BootstrapNamespaceInAnotherAssembly_IsNotExempt()
    {
        var elsewhere = new CompositionRoot(typeof(object).Assembly, SampleRoot + ".Bootstrap");

        var violations = ServiceLocatorRule.Check(SampleScopes.TypeTree(typeof(RootRegistrar)), elsewhere);

        Assert.Equal([Keys.Of<RootRegistrar>("::.ctor/services")], Keys.From(violations));
    }
}
