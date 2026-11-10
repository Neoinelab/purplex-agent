using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Startup;

public sealed class InjectionRouteTests
{
    [Theory]
    [Trait("Scenario", "LDAP-002/S-32")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Choose_ExactImagePathRequiresOneCandidate(int count)
    {
        var rig = new StartupRig();
        rig.Port.Processes = Enumerable.Range(1, count).Select(id => new ProcessInfo(id, rig.Plan.TargetImagePath.ToUpperInvariant()))
            .Append(new ProcessInfo(99, @"C:\Temp\lsass.exe")).ToArray();

        var route = rig.Routes.Choose();

        Assert.Equal(count == 1 ? RouteKind.NewInjection : RouteKind.Blocked, route.Kind);
    }

    [Theory]
    [Trait("Scenario", "LDAP-002/S-33")]
    [InlineData(false, RouteKind.NewInjection)]
    [InlineData(true, RouteKind.Reconnect)]
    public void Choose_LoadedModuleSelectsReconnect(bool loaded, RouteKind expected)
    {
        var rig = new StartupRig();
        rig.Port.DllLoaded = loaded;

        var route = rig.Routes.Choose();

        Assert.Equal(expected, route.Kind);
    }

    [Theory]
    [Trait("Scenario", "LDAP-002/S-35")]
    [InlineData("purplex-ldap.dll")]
    [InlineData("purplex-rules.dll")]
    public async Task RunAsync_MissingLibrary_DoesNotAttemptOrWriteMarker(string fileName)
    {
        var rig = new StartupRig();
        var path = Path.Combine(Path.GetDirectoryName(rig.Plan.DllPath)!, fileName);
        rig.Files.Missing.Add(path);

        await rig.RunAsync(Documents.A);

        Assert.Equal(0, rig.AttemptCalls);
        Assert.Empty(rig.Path.Marker.Writes);
        Assert.Contains(path, rig.Path.InjectionReason, StringComparison.Ordinal);
    }
}
