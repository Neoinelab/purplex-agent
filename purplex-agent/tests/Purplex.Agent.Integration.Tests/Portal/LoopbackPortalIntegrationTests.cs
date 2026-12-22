using Purplex.Agent.Core.Settings;
using System.Net.WebSockets;
using System.Text.Json;
using Purplex.Agent.Communication.Portal;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Integration.Tests.Portal;

/// <summary>WebSocket 어댑터가 실제 소켓의 루프백 모의 포털과 실제 포털에서 같은 계약을 지키는지 본다(PORTAL-001 BR-65~BR-67).</summary>
public sealed class LoopbackPortalIntegrationTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);
    private static readonly PortalIdentity Identity = new("DC01", "127.0.0.1", "2026-11-19T01:02:03Z");

    private static string UrlOf(LoopbackPortal portal) =>
        PortalAddress.WebSocketUrl($"http://127.0.0.1:{portal.Port}", "/ws/agent");

    private static Task<IPortalConnection> ConnectAsync(string url, string? authorization, CancellationToken token) =>
        new WebSocketPortalConnector().ConnectAsync(new PortalConnectRequest { Url = url, Authorization = authorization }, token);

    // Scenario: PORTAL-001/S-67 루프백 모의 포털에 연결해 헤더를 싣고 register를 보낸다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-67")]
    public async Task Connect_LoopbackPortal_SendsHeaderAndRegisterFrame()
    {
        PortalIntegrationSupport.RequireLoopback();
        await using var portal = new LoopbackPortal();
        portal.Start();
        using var cancel = new CancellationTokenSource(Limit);

        await using var connection = await ConnectAsync(UrlOf(portal), "Bearer tok-it-loop", cancel.Token);
        await connection.SendTextAsync(PortalMessages.Register(Identity), cancel.Token);
        var first = await portal.FirstText.WaitAsync(Limit);

        Assert.Equal("/ws/agent", portal.RequestPath);
        Assert.Equal("Bearer tok-it-loop", portal.Authorization);
        using var document = JsonDocument.Parse(first);
        Assert.Equal("register", document.RootElement.GetProperty("messageType").GetString());
    }

    // Scenario: PORTAL-001/S-68 루프백 모의 포털이 401로 답하면 연결 실패 결과가 HTTP 401이다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-68")]
    public async Task Connect_PortalAnswers401_FailsWithTokenHint()
    {
        PortalIntegrationSupport.RequireLoopback();
        await using var portal = new LoopbackPortal { RejectStatus = 401 };
        portal.Start();
        using var cancel = new CancellationTokenSource(Limit);

        var failure = await Assert.ThrowsAsync<PortalHandshakeRejectedException>(() => ConnectAsync(UrlOf(portal), null, cancel.Token));

        Assert.Equal(401, failure.StatusCode);
        Assert.Equal("HTTP 401 (포털 토큰을 확인하세요)", PortalFailureText.Handshake(failure));
    }

    // Scenario: PORTAL-001/S-69 루프백 모의 포털이 닫으면 어댑터가 끊김을 알린다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-69")]
    public async Task Receive_PortalCloses1001_ReportsCloseAndAllowsSecondConnection()
    {
        PortalIntegrationSupport.RequireLoopback();
        await using var portal = new LoopbackPortal
        {
            OnConnected = (socket, token) => socket.CloseOutputAsync(WebSocketCloseStatus.EndpointUnavailable, "going away", token),
        };
        portal.Start();
        using var cancel = new CancellationTokenSource(Limit);

        await using var first = await ConnectAsync(UrlOf(portal), null, cancel.Token);
        var fragment = await first.ReceiveAsync(cancel.Token);
        await using var second = await ConnectAsync(UrlOf(portal), null, cancel.Token);

        Assert.Equal(PortalFragmentKind.Close, fragment.Kind);
        Assert.Equal("포털이 연결을 닫음 (코드 1001)", PortalFailureText.PortalClosed(fragment.CloseCode));
        Assert.Equal(2, portal.ConnectionCount);
    }

    // Scenario: PORTAL-001/S-70 루프백 모의 포털이 10MB를 넘는 메시지를 보내면 1009로 닫는다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-70")]
    public async Task Receive_MessageOverLimit_AgentClosesWith1009()
    {
        PortalIntegrationSupport.RequireLoopback();
        await using var portal = new LoopbackPortal { OnConnected = SendOverLimitAsync };
        portal.Start();
        using var cancel = new CancellationTokenSource(Limit);
        await using var connection = await ConnectAsync(UrlOf(portal), null, cancel.Token);
        var assembler = new PortalFrameAssembler();

        PortalAssembly assembly;
        do
        {
            var fragment = await connection.ReceiveAsync(cancel.Token);
            assembly = assembler.Add(fragment.Data, fragment.EndOfMessage);
        }
        while (assembly.State == PortalAssemblyState.Incomplete);
        await connection.CloseAsync(1009, "message too big", cancel.Token);

        Assert.Equal(PortalAssemblyState.TooLarge, assembly.State);
        Assert.Equal(1009, await portal.CloseCode.WaitAsync(Limit));
    }

    // Scenario: PORTAL-001/S-71 실제 포털에 토큰으로 연결해 register와 heartbeat를 보낸다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-71")]
    public async Task Connect_RealPortal_StaysConnectedForThirtySeconds()
    {
        var url = PortalAddress.WebSocketUrl(PortalIntegrationSupport.RealPortalUrl(), "/ws/agent");
        var token = PortalIntegrationSupport.RealPortalToken();
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(60));

        await using var connection = await ConnectAsync(url, "Bearer " + token, cancel.Token);
        await connection.SendTextAsync(PortalMessages.Register(Identity), cancel.Token);
        await connection.SendTextAsync(PortalMessages.Heartbeat(Identity, new PortalReport([], new PortalCounts(0, 0, 0, 0, 0), 0, AgentLogLevel.Information)), cancel.Token);
        var received = connection.ReceiveAsync(cancel.Token);
        var finished = await Task.WhenAny(received, Task.Delay(TimeSpan.FromSeconds(30), cancel.Token));

        Assert.True(finished != received || (await received).Kind != PortalFragmentKind.Close, "30초 안에 포털이 연결을 닫았습니다");
    }

    private static async Task SendOverLimitAsync(WebSocket socket, CancellationToken token)
    {
        const int Total = 10485761;
        const int Piece = 65536;
        var sent = 0;
        while (sent < Total)
        {
            var size = Math.Min(Piece, Total - sent);
            sent += size;
            await socket.SendAsync(new byte[size], WebSocketMessageType.Text, sent == Total, token);
        }
    }
}
