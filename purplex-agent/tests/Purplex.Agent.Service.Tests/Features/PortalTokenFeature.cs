using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 토큰을 한 번 읽어 포털 연결 헤더에만 싣는다(PORTAL-001 BR-5~BR-11).</summary>
public sealed class PortalTokenFeature
{
    private const string Secret = PortalSamples.TokenText;

    private static string Cause(string kind, string argument) => kind switch
    {
        "read" => $"파일을 읽지 못함 ({argument})",
        "decrypt" => $"복호화 실패 (오류 {argument})",
        _ => "토큰 형식이 올바르지 않음",
    };

    private static PortalTokenFileRead Result(string kind, string argument) => kind switch
    {
        "read" => PortalTokenFileRead.ReadFailed(argument),
        "decrypt" => PortalTokenFileRead.DecryptFailed(Convert.ToUInt32(argument[2..], 16)),
        _ => PortalTokenFileRead.Decrypted(argument),
    };

    // Scenario: PORTAL-001/S-05 정상 토큰은 Bearer 헤더로 실린다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-05")]
    public async Task Start_ValidTokenFile_SendsBearerHeaderAndLogsOnce()
    {
        // Given
        using var rig = new PortalRig();
        // When
        await rig.StartAsync();
        rig.WaitForHandshakes(1);
        // Then
        Assert.Equal("Bearer tok-9f3a-SECRET", rig.Portal.Handshakes[0].Authorization);
        Assert.Equal(1, rig.Log.CountOf("INF", $"포털 토큰을 읽었습니다: {rig.TokenPath}"));
        Assert.Equal(1, rig.Token.Reads);
    }

    // Scenario: PORTAL-001/S-06 토큰 파일이 없으면 헤더 없이 연결하고 경고는 한 번만 남는다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-06")]
    public async Task Start_TokenFileMissing_ConnectsWithoutHeaderAndWarnsOnce()
    {
        // Given
        using var rig = new PortalRig(new PortalRigOptions { Token = PortalTokenFileRead.Missing() });
        rig.Portal.Enqueue(2, PortalPlan.Reject(503));
        // When
        await rig.StartAsync();
        double[] waits = [1, 2];
        for (var index = 0; index < waits.Length; index++)
        {
            Assert.True(rig.WaitForHandshakes(index + 1));
            var wakeAt = rig.Portal.Handshakes[index].At + TimeSpan.FromSeconds(waits[index]);
            Assert.True(PortalRig.WaitUntil(() => rig.Clock.HasTimerDueAt(wakeAt)), "대기 타이머가 가짜 시계에 등록되지 않았습니다");
            rig.AdvanceSeconds(waits[index]);
        }

        // Then
        Assert.True(rig.WaitForConnection());
        Assert.Equal(3, rig.Portal.Handshakes.Count);
        Assert.All(rig.Portal.Handshakes, handshake => Assert.Null(handshake.Authorization));
        Assert.Equal(1, rig.Log.CountOf("WRN", $"포털 토큰 파일이 없어 인증 헤더 없이 연결합니다: {rig.TokenPath}"));
        Assert.Equal(1, rig.Token.Reads);
    }

    // Scenario: PORTAL-001/S-07 토큰 파일을 쓸 수 없으면 오류 로그를 남기고 헤더 없이 연결한다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-07")]
    [InlineData("read", "UnauthorizedAccessException", "UnauthorizedAccessException")]
    [InlineData("decrypt", "0x8009000B", "0x8009000B")]
    [InlineData("text", "tok 9f3a", "")]
    [InlineData("text", "   ", "")]
    public async Task Start_TokenFileUnusable_LogsErrorOnceAndConnectsWithoutHeader(string kind, string argument, string causeArgument)
    {
        // Given
        using var rig = new PortalRig(new PortalRigOptions { Token = Result(kind, argument) });
        // When
        await rig.StartAsync();
        rig.WaitForHandshakes(1);
        // Then
        Assert.Null(rig.Portal.Handshakes[0].Authorization);
        var expected = $"포털 토큰 파일을 쓸 수 없어 인증 헤더 없이 연결합니다: {rig.TokenPath} ({Cause(kind, causeArgument)})";
        Assert.Equal(1, rig.Log.CountOf("ERR", expected));
        Assert.True(rig.WaitForConnection());
    }

    // Scenario: PORTAL-001/S-09 포털이 401로 거부하면 토큰을 확인하라는 원인으로 실패를 남긴다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-09")]
    public async Task Start_PortalAnswers401_LogsTokenHintAndRetriesAfterOneSecond()
    {
        // Given
        using var rig = new PortalRig();
        rig.Portal.Enqueue(PortalPlan.Reject(401));
        // When
        await rig.StartAsync();
        rig.WaitForHandshakes(1);
        PortalRig.WaitUntil(() => rig.Log.Warnings.Count > 0);
        // Then
        var expected = "포털에 연결하지 못했습니다: HTTP 401 (포털 토큰을 확인하세요) (연속 실패 1번, 1.0초 뒤 다시 시도)";
        Assert.Equal(1, rig.Log.CountOf("WRN", expected));
        rig.AdvanceSeconds(1);
        Assert.True(rig.WaitForHandshakes(2));
        var gap = rig.Portal.Handshakes[1].At - rig.Portal.Handshakes[0].At;
        Assert.Equal(TimeSpan.FromSeconds(1), gap);
    }

    // Scenario: PORTAL-001/S-10 토큰 값은 어떤 로그·예외·상태 사유·보낸 메시지에도 없다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-10")]
    public async Task Run_WholeFlow_NeverLeaksTokenOutsideAuthorizationHeader()
    {
        // Given
        using var rig = new PortalRig();
        rig.Get<PortalDispatchTable>().Attach("ldap_config_pull", new ThrowingHandler());
        rig.Portal.Enqueue(PortalPlan.Reject(401), PortalPlan.Accept(connection =>
        {
            connection.Inject("""{"messageType":"health"}""");
            connection.Inject("""{"messageType":"x"}""");
            connection.Inject("""{"messageType":"ldap_config_pull","data":{}}""");
            connection.InjectClose(1011);
        }));
        // When
        await rig.StartAsync();
        rig.WaitForHandshakes(1);
        rig.AdvanceSeconds(1);
        PortalRig.WaitUntil(() => rig.Log.Warnings.Any(line => line.StartsWith("포털 연결이 끊겼습니다", StringComparison.Ordinal)));
        rig.AdvanceSeconds(1);
        rig.WaitForConnection(2);
        rig.StopWithoutAdvancing();
        // Then
        Assert.True(rig.Log.NeverMentions(Secret));
        Assert.DoesNotContain(rig.Reasons, reason => reason.Contains(Secret, StringComparison.Ordinal));
        Assert.DoesNotContain(rig.Portal.Connections.SelectMany(connection => connection.Sent), text => text.Contains(Secret, StringComparison.Ordinal));
        Assert.All(rig.Portal.Handshakes, handshake => Assert.Equal("Bearer " + Secret, handshake.Authorization));
    }

    private sealed class ThrowingHandler : IPortalHandler
    {
        public Task<string?> HandleAsync(string content, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("처리 중 오류");
    }
}
