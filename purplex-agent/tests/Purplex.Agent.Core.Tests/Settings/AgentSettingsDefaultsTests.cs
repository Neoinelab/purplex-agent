using System.Globalization;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

public sealed class AgentSettingsDefaultsTests
{
    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"D:\pd",
        ProgramFilesDirectory = @"D:\pf",
        MachineName = "DC01",
    };

    // Scenario: AGT-001/S-18 아무 설정도 없으면 기본값이다
    [Theory]
    [Trait("Scenario", "AGT-001/S-18")]
    [InlineData("AgentId", "DC01")]
    [InlineData("ProtectionMode", "Both")]
    [InlineData("LdapRulesPath", @"D:\pd\rules\ldap-rules.json")]
    [InlineData("RpcRulesPath", @"D:\pd\rules\rpc-rules.json")]
    [InlineData("RpcPlatformFiltersPath", @"D:\pd\rules\rpc-platform-filters.json")]
    [InlineData("LdapHookDllPath", @"D:\pf\purplex-ldap.dll")]
    [InlineData("RpcHookDllPath", @"D:\pf\purplex-rpc.dll")]
    [InlineData("LogLevel", "Information")]
    [InlineData("LogPath", @"D:\pd\logs\agent-.log")]
    [InlineData("MetricsPort", "9101")]
    public void Create_NoSources_UsesDefault(string key, string expected)
    {
        var result = AgentSettingsFactory.Create(new Dictionary<string, string?>(), Context);

        Assert.Empty(result.Errors);
        Assert.NotNull(result.Settings);
        Assert.Equal(expected, ValueOf(result.Settings, key));
    }

    private static string? ValueOf(AgentSettings settings, string key)
    {
        var property = typeof(AgentSettings).GetProperty(key);
        Assert.NotNull(property);
        return Convert.ToString(property.GetValue(settings), CultureInfo.InvariantCulture);
    }
}
