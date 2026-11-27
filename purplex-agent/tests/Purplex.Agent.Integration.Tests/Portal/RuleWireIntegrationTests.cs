using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Purplex.Agent.Communication.Portal;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Portal.Rules;

namespace Purplex.Agent.Integration.Tests.Portal;

/// <summary>
/// 배포·조회 메시지가 실제 WebSocket 위에서 읽히고 정해진 글자로 답해지는지 본다(PORTAL-002 BR-49).
/// 에이전트 쪽 처리는 Core의 읽기·응답 만들기와 메모리 저장소만 쓰고, DLL 보고는 연결되지 않은 것으로 둔다.
/// </summary>
public sealed class RuleWireIntegrationTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);
    private static readonly PortalIdentity Identity = new("DC01", "127.0.0.1", "2026-11-19T01:02:03Z");

    // Scenario: PORTAL-002/S-59 루프백 모의 포털의 WebSocket으로 배포하고 조회하면 같은 문서가 돌아온다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-59")]
    public async Task PushThenPull_OverLoopbackSocket_ReturnsSameDocument()
    {
        PortalIntegrationSupport.RequireLoopback();
        var replies = new List<string>();
        await using var portal = new LoopbackPortal { OnConnected = (socket, token) => AskAsync(socket, replies, token) };
        portal.Start();
        using var cancel = new CancellationTokenSource(Limit);
        var url = PortalAddress.WebSocketUrl($"http://127.0.0.1:{portal.Port}", "/ws/agent");
        await using var connection = await new WebSocketPortalConnector().ConnectAsync(new PortalConnectRequest { Url = url }, cancel.Token);

        await ServeTwoRequestsAsync(connection, cancel.Token);
        await portal.CloseCode.WaitAsync(Limit);

        using var push = JsonDocument.Parse(replies[0]);
        Assert.True(push.RootElement.GetProperty("payload").GetProperty("header").GetProperty("success").GetBoolean());
        using var pull = JsonDocument.Parse(replies[1]);
        Assert.Equal(PortalRuleSamples.L1, pull.RootElement.GetProperty("payload").GetProperty("document").GetString());
    }

    private static async Task ServeTwoRequestsAsync(IPortalConnection connection, CancellationToken token)
    {
        byte[]? stored = null;
        for (var handled = 0; handled < 2; handled++)
        {
            var fragment = await connection.ReceiveAsync(token);
            var message = PortalReader.Read(fragment.Data, isText: true).Message!;
            string reply;
            if (message.MessageType == "ldap_config_push")
            {
                stored = RuleDeployReader.Read(message).Document;
                reply = PortalMessages.Response(Identity, message.MessageType, RuleResponses.DllNotConnected().Payload);
            }
            else
            {
                var input = new RulePullInput(stored!, DateTimeOffset.UtcNow, new RuleSummary(RuleKind.LdapRuleSet, "5", 1), false);
                reply = PortalMessages.Response(Identity, message.MessageType, RuleResponses.Pulled(input).Payload);
            }

            await connection.SendTextAsync(reply, token);
        }

        await connection.CloseAsync(1000, "done", token);
    }

    private static async Task AskAsync(WebSocket socket, List<string> replies, CancellationToken token)
    {
        foreach (var request in new[] { PortalRuleSamples.LdapPush(PortalRuleSamples.L1), PortalRuleSamples.Pull("ldap") })
        {
            await socket.SendAsync(Encoding.UTF8.GetBytes(request), WebSocketMessageType.Text, true, token);
            var buffer = new byte[65536];
            var result = await socket.ReceiveAsync(buffer, token);
            replies.Add(Encoding.UTF8.GetString(buffer, 0, result.Count));
        }
    }
}
