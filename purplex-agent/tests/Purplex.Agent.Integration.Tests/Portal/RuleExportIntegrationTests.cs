using System.Text;
using System.Text.Json;
using Purplex.Agent.Communication.Portal;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Tests.Contracts;

namespace Purplex.Agent.Integration.Tests.Portal;

/// <summary>선적재 REST 어댑터가 루프백 모의 포털과 실제 포털에서 같은 계약을 지키는지 본다(PORTAL-002 BR-37·BR-38·BR-49).</summary>
public sealed class RuleExportIntegrationTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private static async Task<(RuleExportResponse Response, byte[] Body)> FetchAsync(RuleExportRequest request, CancellationToken token)
    {
        var response = await new HttpRuleExportSource().GetAsync(request, token);
        using var buffer = new MemoryStream();
        await response.Body.CopyToAsync(buffer, token);
        return (response, buffer.ToArray());
    }

    // Scenario: PORTAL-002/S-58 루프백 모의 포털의 REST에서 선적재 문서를 받는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-58")]
    public async Task Fetch_LoopbackPortal_SendsRequestAndReturnsBodyBytes()
    {
        PortalIntegrationSupport.RequireLoopback();
        var expected = new UTF8Encoding(false).GetBytes(ContractSamples.ReadText("portal-ws/rule-export-ldap.portal.json"));
        await using var portal = new LoopbackRestPortal { Body = expected };
        portal.Start();
        using var cancel = new CancellationTokenSource(Limit);
        var url = RuleExportAddress.Build($"http://127.0.0.1:{portal.Port}", "DC01", RuleDeployKind.Ldap);

        var (response, body) = await FetchAsync(new RuleExportRequest(url) { Authorization = "Bearer tok-it-loop" }, cancel.Token);

        Assert.Equal("/api/rule/config/export?agent_id=DC01&kind=LdapRuleSet", portal.RequestPath);
        Assert.Equal("Bearer tok-it-loop", portal.Authorization);
        Assert.Equal("application/json", portal.Accept);
        Assert.Equal(200, response.StatusCode);
        Assert.Equal(expected, body);
    }

    // Scenario: PORTAL-002/S-60 실제 포털의 규칙 내보내기 REST가 JSON 규칙 문서를 돌려준다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-60")]
    public async Task Fetch_RealPortal_ReturnsJsonRuleDocument()
    {
        var portalUrl = PortalIntegrationSupport.RealPortalUrl();
        var token = PortalIntegrationSupport.RealPortalToken();
        using var cancel = new CancellationTokenSource(Limit);
        var url = RuleExportAddress.Build(portalUrl, Environment.MachineName, RuleDeployKind.Ldap);

        var (response, body) = await FetchAsync(new RuleExportRequest(url) { Authorization = "Bearer " + token }, cancel.Token);

        Assert.InRange(response.StatusCode, 200, 299);
        Assert.StartsWith("application/json", response.ContentType, StringComparison.OrdinalIgnoreCase);
        if (body.Length > 0)
        {
            using var document = JsonDocument.Parse(body);
            Assert.Equal("LdapRuleSet", document.RootElement.GetProperty("kind").GetString());
        }
    }
}
