using System.Text;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Startup;

public sealed class LibraryLoadAttemptTests
{
    [Fact]
    [Trait("Scenario", "LDAP-002/S-36")]
    public void Run_LoadConfirmed_UsesUnicodeAndReleasesResources()
    {
        var port = new RecordingLoadPort();

        var result = new LibraryLoadAttempt(port).Run(new InjectionRequest(42, @"C:\보호\purplex-ldap.dll"));

        Assert.True(result.Succeeded);
        Assert.Equal(Encoding.Unicode.GetBytes(@"C:\보호\purplex-ldap.dll" + '\0'), port.WrittenBytes);
        Assert.Contains("메모리 해제", port.Calls);
        Assert.Collection(port.Closed, value => Assert.Equal(30, value), value => Assert.Equal(10, value));
    }

    [Theory]
    [Trait("Scenario", "LDAP-002/S-37")]
    [InlineData(AttemptSteps.ReadModules, false, false)]
    [InlineData(AttemptSteps.OpenTarget, false, false)]
    [InlineData(AttemptSteps.Allocate, false, true)]
    [InlineData(AttemptSteps.WritePath, true, true)]
    [InlineData(AttemptSteps.GetAddress, true, true)]
    [InlineData(AttemptSteps.CreateThread, true, true)]
    [InlineData(AttemptSteps.CheckModule, true, true)]
    public void Run_StageFails_ReleasesOnlyAcquiredResources(string step, bool freesMemory, bool closesTarget)
    {
        var port = new RecordingLoadPort { Failure = step };

        var result = new LibraryLoadAttempt(port).Run(new InjectionRequest(42, @"C:\purplex-ldap.dll"));

        Assert.False(result.Succeeded);
        Assert.Equal(step, result.Step);
        Assert.Equal(freesMemory, port.Calls.Contains("메모리 해제"));
        Assert.Equal(closesTarget, port.Closed.Contains(10));
    }

    [Theory]
    [Trait("Scenario", "LDAP-002/S-38")]
    [InlineData(WaitOutcome.TimedOut)]
    [InlineData(WaitOutcome.Failed)]
    public void Run_ThreadCompletionUnknown_KeepsRemotePath(WaitOutcome outcome)
    {
        var port = new RecordingLoadPort { Wait = outcome };

        var result = new LibraryLoadAttempt(port).Run(new InjectionRequest(42, @"C:\purplex-ldap.dll"));

        Assert.Equal(AttemptSteps.WaitThread, result.Step);
        Assert.DoesNotContain("메모리 해제", port.Calls);
        Assert.Collection(port.Closed, value => Assert.Equal(30, value), value => Assert.Equal(10, value));
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-36")]
    public void Run_AlreadyLoaded_DoesNotOpenTarget()
    {
        var port = new RecordingLoadPort { AlreadyLoaded = true };

        var result = new LibraryLoadAttempt(port).Run(new InjectionRequest(42, @"C:\purplex-ldap.dll"));

        Assert.True(result.Succeeded);
        Assert.Equal("모듈 목록 읽기", Assert.Single(port.Calls));
    }
}
