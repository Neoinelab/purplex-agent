using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>포털 설정 키 8개의 기본값과 오류 문구(PORTAL-001 BR-1~BR-4).</summary>
public sealed class PortalSettingsTests
{
    private const string UrlAllowed = "http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL";
    private const string PathAllowed = "/로 시작하고 ?와 #이 없는 경로";
    private const string RangeAllowed = "1~3600";
    private const string MaxAllowed = "ReconnectInitialDelaySec 이상 3600 이하의 정수";

    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"D:\pd",
        ProgramFilesDirectory = @"D:\pf",
        MachineName = "DC01",
    };

    private static AgentSettingsResult Create(params (string Key, string Value)[] values) =>
        AgentSettingsFactory.Create(values.ToDictionary(pair => $"Agent:{pair.Key}", pair => (string?)pair.Value), Context);

    // Scenario: PORTAL-001/S-01 포털 키가 없는 설정 파일은 기본값을 쓴다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-01")]
    public void Create_NoPortalKeys_UsesDefaults()
    {
        var result = Create();

        Assert.Empty(result.Errors);
        var settings = result.Settings!;
        Assert.Equal("https://mgmt-server:443", settings.ServerPortalUrl);
        Assert.Equal("/ws/agent", settings.WebSocketPath);
        Assert.True(settings.PortalTls);
        Assert.False(settings.PortalInsecureSkipVerify);
        Assert.Equal(string.Empty, settings.TlsCaCertPath);
        Assert.Equal(30, settings.HeartbeatIntervalSec);
        Assert.Equal(1, settings.ReconnectInitialDelaySec);
        Assert.Equal(60, settings.ReconnectMaxDelaySec);
    }

    // Scenario: PORTAL-001/S-02 허용 밖의 값은 정해진 오류 문구가 된다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-02")]
    [InlineData("ServerPortalUrl", "ftp://portal", UrlAllowed)]
    [InlineData("ServerPortalUrl", "https://admin:pw@portal", UrlAllowed)]
    [InlineData("ServerPortalUrl", "https://portal/?a=1", UrlAllowed)]
    [InlineData("ServerPortalUrl", "https://portal/#x", UrlAllowed)]
    [InlineData("ServerPortalUrl", "portal:443", UrlAllowed)]
    [InlineData("WebSocketPath", "ws/agent", PathAllowed)]
    [InlineData("WebSocketPath", "/ws/agent?x=1", PathAllowed)]
    [InlineData("PortalTls", "yes", "true, false")]
    [InlineData("PortalInsecureSkipVerify", "1", "true, false")]
    [InlineData("TlsCaCertPath", @"certs\ca.cer", "빈 값 또는 절대 경로")]
    [InlineData("HeartbeatIntervalSec", "0", RangeAllowed)]
    [InlineData("HeartbeatIntervalSec", "3601", RangeAllowed)]
    [InlineData("ReconnectInitialDelaySec", "0", RangeAllowed)]
    [InlineData("ReconnectMaxDelaySec", "3601", MaxAllowed)]
    [InlineData("ReconnectMaxDelaySec", "abc", MaxAllowed)]
    public void Create_ValueOutOfRange_ReportsOneError(string key, string value, string allowed)
    {
        var result = Create((key, value));

        Assert.Null(result.Settings);
        var message = Assert.Single(result.Errors);
        Assert.Equal($"설정 오류: Agent:{key} 값 '{value}'이(가) 올바르지 않습니다 (허용: {allowed})", message);
    }

    // Scenario: PORTAL-001/S-03 재연결 상한이 시작값보다 작으면 허용 자리에 지금 시작값이 나온다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-03")]
    public void Create_MaxDelayBelowInitial_ShowsCurrentInitialInAllowedText()
    {
        var below = Create(("ReconnectInitialDelaySec", "5"), ("ReconnectMaxDelaySec", "4"));
        var equal = Create(("ReconnectInitialDelaySec", "5"), ("ReconnectMaxDelaySec", "5"));

        var message = Assert.Single(below.Errors);
        Assert.Equal("설정 오류: Agent:ReconnectMaxDelaySec 값 '4'이(가) 올바르지 않습니다 (허용: ReconnectInitialDelaySec(5) 이상 3600 이하의 정수)", message);
        Assert.Empty(equal.Errors);
    }

    // Scenario: PORTAL-001/S-04 설정 파일에 넣은 토큰 값은 모르는 키로만 다루고 값을 남기지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-04")]
    public void Create_PortalTokenKey_IsUnknownKeyAndValueIsNotKept()
    {
        var result = Create(("PortalToken", PortalSamples.TokenText));

        Assert.Empty(result.Errors);
        Assert.Equal(["Agent:PortalToken"], result.UnknownKeys);
        var everything = string.Join('\n', [.. result.Errors, .. result.UnknownKeys, result.Settings!.ToString()]);
        Assert.DoesNotContain(PortalSamples.TokenText, everything, StringComparison.Ordinal);
    }
}
