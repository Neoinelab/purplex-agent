using Purplex.Agent.Core.Startup;
using Purplex.Agent.Injection.Processes;

namespace Purplex.Agent.Injection.Tests;

public sealed class ServiceLoadGuardTests
{
    [Fact]
    [Trait("Scenario", "LDAP-002/S-03")]
    public void Run_ConsoleProcess_RefusesBeforeCallingPort()
    {
        using var port = new WindowsInjectionPort();
        var attempt = new ServiceLibraryLoad(new LibraryLoadAttempt(port), port);

        var result = attempt.Run(new InjectionRequest(-1, @"C:\purplex-ldap.dll"));

        Assert.False(result.Succeeded);
        Assert.Equal("서비스로 실행되지 않아 주입하지 않습니다", result.Step);
        Assert.Equal(0, result.ErrorCode);
        Assert.Equal(new PortResult(0, 5), port.OpenTarget(-1));
    }
}
