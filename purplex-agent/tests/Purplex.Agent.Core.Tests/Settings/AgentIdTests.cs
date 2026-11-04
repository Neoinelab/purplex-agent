using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

public sealed class AgentIdTests
{
    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"D:\pd",
        ProgramFilesDirectory = @"D:\pf",
        MachineName = "DC01",
    };

    // Scenario: AGT-001/S-26 AgentId auto는 컴퓨터 이름이 된다
    [Theory]
    [Trait("Scenario", "AGT-001/S-26")]
    [InlineData("auto", "DC01")]
    [InlineData("AUTO", "DC01")]
    [InlineData("dc-a17", "dc-a17")]
    public void Create_AgentIdValue_ResolvesToMachineNameOnlyForAuto(string value, string expected)
    {
        var values = new Dictionary<string, string?> { ["Agent:AgentId"] = value };

        var result = AgentSettingsFactory.Create(values, Context);

        Assert.NotNull(result.Settings);
        Assert.Equal(expected, result.Settings.AgentId);
    }
}
