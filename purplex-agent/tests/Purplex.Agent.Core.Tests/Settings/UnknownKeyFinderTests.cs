using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

/// <summary>판정 주기 키는 이제 아는 키다(HEALTH-001 BR-4, PORTAL-001 BR-3을 바꿈).</summary>
public sealed class UnknownKeyFinderTests
{
    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"C:\ProgramData\PurpleXAgent",
        ProgramFilesDirectory = @"C:\Program Files\PurpleXAgent",
        MachineName = "DC01",
    };

    // Scenario: HEALTH-001/S-06 판정 주기 키는 더 이상 모르는 키가 아니다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-06")]
    public void Create_HealthAndRestHeartbeatKeys_OnlyRestHeartbeatIsUnknown()
    {
        var values = new Dictionary<string, string?>
        {
            ["Agent:HealthCheckIntervalSec"] = "60",
            ["Agent:RestHeartbeatIntervalSec"] = "5",
        };

        var result = AgentSettingsFactory.Create(values, Context);

        Assert.Empty(result.Errors);
        Assert.Equal(["Agent:RestHeartbeatIntervalSec"], result.UnknownKeys);
        Assert.Equal(60, result.Settings!.HealthCheckIntervalSec);
    }

    // Scenario: RPC-006/S-15 옛 설정 키는 알 수 없는 키로 무시된다
    [Fact]
    [Trait("Scenario", "RPC-006/S-15")]
    public void Create_RemovedPlatformFiltersPathKey_IsIgnoredAsUnknown()
    {
        // Given
        var values = new Dictionary<string, string?>
        {
            ["Agent:RpcPlatformFiltersPath"] = @"D:\pd\rules\rpc-platform-filters.json",
        };
        // When
        var result = AgentSettingsFactory.Create(values, Context);
        // Then
        Assert.Empty(result.Errors);
        Assert.NotNull(result.Settings);
        Assert.Equal(["Agent:RpcPlatformFiltersPath"], result.UnknownKeys);
    }
}
