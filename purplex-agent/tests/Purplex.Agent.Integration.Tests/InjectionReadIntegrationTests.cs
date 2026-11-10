using Purplex.Agent.Injection.Processes;

namespace Purplex.Agent.Integration.Tests;

public sealed class InjectionReadIntegrationTests
{
    [Fact]
    [Trait("Scenario", "LDAP-002/S-34")]
    public void ReadModules_CurrentProcess_ContainsKernelLibrary()
    {
        using var port = new WindowsInjectionPort();

        var result = port.ReadModules(Environment.ProcessId);

        Assert.Equal(0, result.ErrorCode);
        Assert.NotNull(result.Names);
        Assert.Contains(result.Names, name => string.Equals(name, "kernel32.dll", StringComparison.OrdinalIgnoreCase));
    }
}
