using System.Diagnostics;
using Purplex.Agent.Core.Enrichment;
using Purplex.Agent.Infrastructure.ActiveDirectory;
using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Integration.Tests.ActiveDirectory;

/// <summary>실제 AD에서 객체 종류와 하위 개수를 조회한다(PIPE-001 BR-50~BR-52). activeDirectory.* 값이 있을 때만 돈다.</summary>
public sealed class DirectoryLookupIntegrationTests
{
    // Scenario: PIPE-001/S-52 실제 AD에서 객체 종류와 하위 개수를 조회한다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-52")]
    public async Task Look_ContainerAndMissingDn_GivesTypeChildrenAndMissing()
    {
        var host = IntegrationValues.Require("activeDirectory.host");
        var containerDn = IntegrationValues.Require("activeDirectory.containerDn");
        var missingDn = IntegrationValues.Require("activeDirectory.missingDn");
        var lookup = new LdapDirectoryLookup(host);
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var watch = Stopwatch.StartNew();
        var container = await lookup.LookAsync(new DirectoryQuery(containerDn, CountChildren: true), cancel.Token);
        var containerElapsed = watch.Elapsed;
        watch.Restart();
        var missing = await lookup.LookAsync(new DirectoryQuery(missingDn, CountChildren: false), cancel.Token);
        var missingElapsed = watch.Elapsed;

        Assert.True(container.Found);
        Assert.Equal("organizationalUnit", container.ObjectClasses[^1]);
        Assert.True(container.ChildCount >= 1, $"하위 개수 {container.ChildCount}");
        Assert.False(missing.Found);
        Assert.True(containerElapsed < TimeSpan.FromMilliseconds(1000), $"조회 {containerElapsed.TotalMilliseconds}ms");
        Assert.True(missingElapsed < TimeSpan.FromMilliseconds(1000), $"조회 {missingElapsed.TotalMilliseconds}ms");
    }
}
