using System.Net.WebSockets;
using System.Text;
using Purplex.Agent.Communication.Portal;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Tests.PortalLogs;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Portal;

namespace Purplex.Agent.Integration.Tests.Portal;

/// <summary>실제 WebSocket 소켓의 루프백 모의 포털로 로그 파일 조각 두 개를 주고받는다(PORTAL-003 BR-39, BR-40, BR-56).</summary>
public sealed class LogDownloadIntegrationTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);
    private static readonly PortalIdentity Identity = new("DC01", "127.0.0.1", "2026-11-19T01:02:03Z");

    private static Task SendRequestAsync(WebSocket socket, CancellationToken token) =>
        socket.SendAsync(
            Encoding.UTF8.GetBytes(LogSamples.DownloadRequest("agent-20261118.log")),
            WebSocketMessageType.Text,
            endOfMessage: true,
            token);

    // Scenario: PORTAL-003/S-63 루프백 모의 포털의 실제 WebSocket으로 로그 파일 조각을 받는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-63")]
    public async Task Download_LoopbackPortal_ReceivesTwoChunksInOrder()
    {
        PortalIntegrationSupport.RequireLoopback();
        using var folder = new TempFolder();
        var content = LogSamples.Pattern(3145728);
        File.WriteAllBytes(folder.PathOf("agent-20261118.log"), content);
        await using var portal = new LoopbackPortal { OnConnected = SendRequestAsync };
        portal.Start();
        using var cancel = new CancellationTokenSource(Limit);
        var url = PortalAddress.WebSocketUrl($"http://127.0.0.1:{portal.Port}", "/ws/agent");
        await using var connection = await new WebSocketPortalConnector().ConnectAsync(new PortalConnectRequest { Url = url }, cancel.Token);
        await connection.SendTextAsync(PortalMessages.Register(Identity), cancel.Token);

        var request = await ReceiveRequestAsync(connection, cancel.Token);
        var logPath = folder.PathOf("agent-.log");
        var handler = new LogFileDownloadHandler(new LogFolderReader(logPath), LogFileNamePattern.From(logPath));
        foreach (var payload in handler.Handle(request.Content).Payloads)
        {
            await connection.SendTextAsync(PortalMessages.Response(Identity, request.MessageType, payload), cancel.Token);
        }

        await WaitForTextsAsync(portal, 3, cancel.Token);
        var chunks = portal.Texts.Skip(1).ToList();
        Assert.Equal(2, chunks.Count);
        Assert.Equal([0, 1], chunks.Select(text => LogSamples.Parse(text).GetProperty("payload").GetProperty("chunkIndex").GetInt32()));
        var payloads = chunks.Select(text => LogSamples.Parse(text).GetProperty("payload").GetRawText());
        Assert.Equal(content, LogSamples.Joined(payloads));
    }

    private static async Task<PortalMessage> ReceiveRequestAsync(IPortalConnection connection, CancellationToken token)
    {
        var assembler = new PortalFrameAssembler();
        while (true)
        {
            var fragment = await connection.ReceiveAsync(token);
            var assembly = assembler.Add(fragment.Data, fragment.EndOfMessage);
            if (assembly.State == PortalAssemblyState.Complete)
            {
                return PortalReader.Read(assembly.Bytes!, isText: true).Message!;
            }
        }
    }

    private static async Task WaitForTextsAsync(LoopbackPortal portal, int count, CancellationToken token)
    {
        while (portal.Texts.Count < count)
        {
            await Task.Delay(50, token);
        }
    }
}
