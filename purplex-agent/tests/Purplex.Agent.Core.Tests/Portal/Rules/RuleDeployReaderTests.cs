using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>배포 메시지에서 규칙 문서를 꺼내는 방법(PORTAL-002 BR-1·BR-2).</summary>
public sealed class RuleDeployReaderTests
{
    private static RuleDeployRead ReadMessage(string text)
    {
        var message = PortalReader.Read(Encoding.UTF8.GetBytes(text), isText: true).Message!;
        return RuleDeployReader.Read(message);
    }

    // Scenario: PORTAL-002/S-01 배포 메시지의 document 문자열이 규칙 문서가 된다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-01")]
    [InlineData("""{"messageType":"rpc_config_push","data":{"document":"{\"kind\":\"RpcRuleSet\"}"}}""", """{"kind":"RpcRuleSet"}""")]
    [InlineData("""{"messageType":"ldap_config_push","document":"{\"rules\":[]}"}""", """{"rules":[]}""")]
    [InlineData("""{"messageType":"ldap_config_push","data":{"document":""}}""", "")]
    public void Read_DocumentString_BecomesUtf8DocumentBytes(string message, string document)
    {
        var read = ReadMessage(message);

        Assert.Equal(Encoding.UTF8.GetBytes(document), read.Document);
    }

    // Scenario: PORTAL-002/S-02 document가 없거나 문자열이 아니면 M4로 답한다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-02")]
    [InlineData("""{"messageType":"ldap_config_push","data":{"rules":[]}}""")]
    [InlineData("""{"messageType":"ldap_config_push","data":{"document":{"rules":[]}}}""")]
    [InlineData("""{"messageType":"rpc_config_push","data":{"document":null}}""")]
    public void Read_DocumentMissingOrNotString_HasNoDocumentAndAnswersM4(string message)
    {
        var read = ReadMessage(message);

        Assert.Null(read.Document);
        var payload = RuleResponses.MissingDocument().Payload;
        using var parsed = JsonDocument.Parse(payload);
        Assert.Equal(["header"], parsed.RootElement.EnumerateObject().Select(p => p.Name).ToArray());
        var header = parsed.RootElement.GetProperty("header");
        Assert.False(header.GetProperty("success").GetBoolean());
        Assert.Equal("규칙 배포 요청에 document 문자열이 없습니다", header.GetProperty("message").GetString());
    }
}
