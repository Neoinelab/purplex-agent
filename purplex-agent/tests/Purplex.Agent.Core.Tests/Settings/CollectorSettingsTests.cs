using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

/// <summary>Collector 설정 키 11개의 기본값, 허용 범위, 오류 문구(COLL-001 BR-74~BR-76, 4.6절).</summary>
public sealed class CollectorSettingsTests
{
    private const string UrlAllowed = "GrpcTls에 맞는 http:// 또는 https://로 시작하고 포트가 있으며 경로·쿼리·조각·사용자 정보가 없는 절대 URL";

    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"D:\pd",
        ProgramFilesDirectory = @"D:\pf",
        MachineName = "DC01",
    };

    private static AgentSettingsResult Create(params (string Key, string Value)[] values) =>
        AgentSettingsFactory.Create(values.ToDictionary(pair => $"Agent:{pair.Key}", pair => (string?)pair.Value), Context);

    private static string Error(string key, string value, string allowed) =>
        $"설정 오류: Agent:{key} 값 '{value}'이(가) 올바르지 않습니다 (허용: {allowed})";

    [Theory]
    [InlineData("1", 1)]
    [InlineData("2500", 2500)]
    [InlineData("1000000", 1000000)]
    public void Create_StreamMaxMessagesConfigured_UsesValueFromSettings(string value, int expected)
    {
        var result = Create(("GrpcStreamMaxMessages", value));

        Assert.Empty(result.Errors);
        Assert.Empty(result.UnknownKeys);
        Assert.Equal(expected, result.Settings!.GrpcStreamMaxMessages);
    }

    // Scenario: COLL-001/S-22 ClusterDiscoveryIntervalSec 값 규칙
    [Theory]
    [Trait("Scenario", "COLL-001/S-22")]
    [InlineData(null, 10)]
    [InlineData("0", null)]
    [InlineData("-5", null)]
    [InlineData("3", 5)]
    [InlineData("5", 5)]
    [InlineData("86400", 86400)]
    public void Create_DiscoveryInterval_GivesRefreshPeriodWithoutWarning(string? value, int? seconds)
    {
        var result = value is null ? Create() : Create(("ClusterDiscoveryIntervalSec", value));

        Assert.Empty(result.Errors);
        Assert.Empty(result.UnknownKeys);
        var period = CollectorRefreshPeriod.Of(result.Settings!.ClusterDiscoveryIntervalSec);
        Assert.Equal(seconds is null ? null : TimeSpan.FromSeconds(seconds.Value), period);
    }

    // Scenario: COLL-001/S-22 ClusterDiscoveryIntervalSec 값 규칙
    [Theory]
    [Trait("Scenario", "COLL-001/S-22")]
    [InlineData("86401")]
    [InlineData("abc")]
    public void Create_DiscoveryIntervalOutOfRange_ReportsError(string value)
    {
        var result = Create(("ClusterDiscoveryIntervalSec", value));

        Assert.Null(result.Settings);
        Assert.Equal([Error("ClusterDiscoveryIntervalSec", value, "86400 이하의 정수")], result.Errors);
    }

    // Scenario: COLL-001/S-57 새 키의 기본값
    [Fact]
    [Trait("Scenario", "COLL-001/S-57")]
    public void Create_NoCollectorKeys_UsesDefaults()
    {
        var result = Create();

        Assert.Empty(result.Errors);
        var settings = result.Settings!;
        Assert.Empty(settings.LdapCollectorUrls);
        Assert.Empty(settings.RpcCollectorUrls);
        Assert.Equal(10, settings.ClusterDiscoveryIntervalSec);
        Assert.Equal(60, settings.TopologyRefreshIntervalSec);
        Assert.Equal(10000, settings.GrpcStreamMaxMessages);
        Assert.Equal(60, settings.GrpcStreamMaxAgeMinutes);
        Assert.False(settings.GrpcTls);
        Assert.Equal(string.Empty, settings.GrpcTlsCertPath);
        Assert.Equal(string.Empty, settings.GrpcTlsKeyPath);
        Assert.Equal(string.Empty, settings.GrpcTlsCaCertPath);
        Assert.False(settings.GrpcInsecureSkipVerify);
        Assert.False(settings.SentEventLogEnabled);
    }

    // Scenario: COLL-001/S-58 허용 밖의 값은 정해진 문구로 시작하지 않는다
    [Theory]
    [Trait("Scenario", "COLL-001/S-58")]
    [InlineData("TopologyRefreshIntervalSec", "5", "10~3600 정수")]
    [InlineData("GrpcStreamMaxMessages", "0", "1~1000000 정수")]
    [InlineData("GrpcStreamMaxMessages", "1000001", "1~1000000 정수")]
    [InlineData("GrpcStreamMaxAgeMinutes", "1441", "1~1440 정수")]
    [InlineData("GrpcTls", "yes", "true, false")]
    [InlineData("GrpcTlsCertPath", @"certs\a.crt", "빈 값 또는 절대 경로")]
    public void Create_ValueOutOfRange_ReportsOneError(string key, string value, string allowed)
    {
        var result = Create((key, value));

        Assert.Null(result.Settings);
        Assert.Equal([Error(key, value, allowed)], result.Errors);
    }

    // Scenario: COLL-001/S-79 없앤 GrpcOutputMode 키는 모르는 키로 알리고 시작한다
    [Fact]
    [Trait("Scenario", "COLL-001/S-79")]
    public void Create_RemovedOutputModeKey_ReportsUnknownKeyAndStarts()
    {
        var result = Create(("GrpcOutputMode", "raw"));

        Assert.Empty(result.Errors);
        Assert.Equal(["Agent:GrpcOutputMode"], result.UnknownKeys);
    }

    // Scenario: COLL-001/S-59 목록 키의 항목은 모르는 키가 아니고 ServerGrpcUrls는 모르는 키다
    [Fact]
    [Trait("Scenario", "COLL-001/S-59")]
    public void Create_ListKeyItemsAndServerGrpcUrls_ReadsListAndReportsOnlyServerGrpcUrls()
    {
        var result = Create(
            ("LdapCollectorUrls:0", "http://10.9.0.1:3030"),
            ("LdapCollectorUrls:1", "http://10.9.0.2:3030"),
            ("ServerGrpcUrls:0", "http://10.9.0.3:3030"));

        Assert.Empty(result.Errors);
        Assert.Equal(["http://10.9.0.1:3030", "http://10.9.0.2:3030"], result.Settings!.LdapCollectorUrls);
        Assert.Equal(["Agent:ServerGrpcUrls:0"], result.UnknownKeys);
    }

    // Scenario: COLL-001/S-60 비상 주소 형식
    [Theory]
    [Trait("Scenario", "COLL-001/S-60")]
    [InlineData("false", "http://10.0.80.11:3030")]
    [InlineData("false", "http://10.0.80.11:3030/")]
    [InlineData("true", "https://collector-a:3030")]
    public void Create_FallbackAddressMatchingTls_IsAccepted(string tls, string address)
    {
        var result = Create(("GrpcTls", tls), ("RpcCollectorUrls:0", address));

        Assert.Empty(result.Errors);
        Assert.Equal([address], result.Settings!.RpcCollectorUrls);
    }

    // Scenario: COLL-001/S-60 비상 주소 형식
    [Theory]
    [Trait("Scenario", "COLL-001/S-60")]
    [InlineData("https://10.0.80.11:3030")]
    [InlineData("http://10.0.80.11")]
    [InlineData("http://10.0.80.11:3030/ingest")]
    [InlineData("http://u:p@10.0.80.11:3030")]
    public void Create_FallbackAddressWithWrongShape_ReportsError(string address)
    {
        var result = Create(("GrpcTls", "false"), ("RpcCollectorUrls:0", address));

        Assert.Null(result.Settings);
        Assert.Equal([Error("RpcCollectorUrls:0", address, UrlAllowed)], result.Errors);
    }
}
