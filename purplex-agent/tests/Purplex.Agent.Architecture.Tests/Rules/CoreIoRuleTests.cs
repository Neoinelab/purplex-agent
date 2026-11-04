using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Products;
using Purplex.Agent.Architecture.Tests.Samples.CoreIo;
using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Rules;

public sealed class CoreIoRuleTests
{
    [Fact]
    [Trait("Scenario", "HAR-001/S-12")]
    public void CheckReferences_NonFrameworkReference_IsReportedButAgentReferenceIsLeftToA1()
    {
        var core = new ProductReferences(
            new ProductProject("Purplex.Agent.Core", "Purplex.Agent.Core"),
            ["System.Runtime", "System.Collections", "System.Text.Json", "Serilog", "Purplex.Agent.Infrastructure"]);
        var agents = new AgentAssemblyNames([core.Project.AssemblyName]);
        HashSet<string> framework = ["System.Runtime", "System.Collections", "System.Text.Json"];

        var violations = CoreReferenceRule.Check(core, agents, framework);

        Assert.Equal(["Purplex.Agent.Core -> Serilog"], Keys.From(violations));
    }

    [Theory]
    [Trait("Scenario", "HAR-001/S-13")]
    [InlineData(typeof(FileUser), " -> System.IO.File::ReadAllText")]
    [InlineData(typeof(EnvUser), " -> System.Environment::GetEnvironmentVariable")]
    [InlineData(typeof(ClockUser), " -> System.DateTime::get_UtcNow")]
    [InlineData(typeof(HttpUser), " -> System.Net.Http.HttpClient::.ctor")]
    [InlineData(typeof(PathReader), " -> System.IO.StreamReader::.ctor")]
    [InlineData(typeof(LambdaUser), " -> System.IO.Directory::Exists")]
    [InlineData(typeof(AsyncUser), " -> System.IO.File::ReadAllTextAsync")]
    [InlineData(typeof(NativeMethods), "::Ping -> P/Invoke")]
    public void CheckUsage_ForbiddenApi_ReportsEnclosingUserType(Type sample, string suffix)
    {
        var scope = SampleScopes.TypeTree(sample);

        var violations = CoreIoUsageRule.Check(scope);

        Assert.Equal([Keys.Of(sample, suffix)], Keys.From(violations));
    }

    [Fact]
    [Trait("Scenario", "HAR-001/S-14")]
    public void CheckUsage_PureApisAndInjectedClock_ReportsNothing()
    {
        var scope = SampleScopes.TypeTree(typeof(PureUser));

        var violations = CoreIoUsageRule.Check(scope);

        Assert.Empty(violations);
    }
}
