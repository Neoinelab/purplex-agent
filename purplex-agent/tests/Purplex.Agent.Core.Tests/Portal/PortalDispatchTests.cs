using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>메시지 종류 표와 나누기 표(PORTAL-001 BR-34~BR-36, BR-39~BR-41).</summary>
public sealed class PortalDispatchTests
{
    private static readonly CancellationToken Token = CancellationToken.None;

    private static PortalMessage Parse(string text)
    {
        var result = PortalReader.Read(PortalSamples.Utf8(text), isText: true);
        return result.Message ?? throw new InvalidOperationException("읽을 수 있는 메시지여야 합니다");
    }

    // Scenario: PORTAL-001/S-33 에이전트가 아는 메시지 종류는 계약 목록 14개와 같다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-33")]
    public void All_KnownTypes_EqualContractList()
    {
        var expected = PortalSamples.FixtureLines("message-types.tsv")
            .Select(line => line.Split('\t'))
            .Select(parts => new PortalMessageTypeInfo(parts[0], parts[1], parts[2]))
            .ToArray();
        var legacy = PortalSamples.FixtureLines("legacy-types.txt");

        Assert.Equal(14, expected.Length);
        Assert.Equal(expected, PortalMessageTypes.All);
        Assert.DoesNotContain(PortalMessageTypes.All, info => legacy.Contains(info.Name));
    }

    // Scenario: PORTAL-001/S-36 옛 이름과 받을 일이 없는 이름은 모르는 메시지이다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-36")]
    [InlineData("health_request")]
    [InlineData("rule_config_pull")]
    [InlineData("config_pull")]
    [InlineData("config_request")]
    [InlineData("log_download")]
    [InlineData("event_failure")]
    [InlineData("log_runtime_appended")]
    [InlineData("Health")]
    [InlineData("")]
    public async Task Dispatch_LegacyOrUnexpectedName_IsUnknownWithoutResponse(string name)
    {
        var message = Parse($$"""{"messageType":"{{name}}"}""");

        var result = await new PortalDispatchTable().DispatchAsync(message, Token);

        Assert.Equal(PortalDispatchKind.Unknown, result.Kind);
        Assert.Equal($"알 수 없는 포털 메시지를 무시합니다: {name}", result.LogLine);
        Assert.Null(result.ResponsePayload);
    }

    // Scenario: PORTAL-001/S-39 뒤 스펙이 맡는 종류는 처리가 붙기 전까지 경고만 남긴다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-39")]
    [InlineData("ldap_config_push")]
    [InlineData("ldap_config_pull")]
    [InlineData("rpc_config_push")]
    [InlineData("rpc_config_pull")]
    [InlineData("log_level_change")]
    [InlineData("log_runtime")]
    [InlineData("log_runtime_stop")]
    [InlineData("log_file_list")]
    [InlineData("log_file_download")]
    public async Task Dispatch_TypeOwnedByLaterSpec_IsNotYetHandled(string type)
    {
        var message = Parse($$$"""{"messageType":"{{{type}}}","data":{}}""");

        var result = await new PortalDispatchTable().DispatchAsync(message, Token);

        Assert.Equal(PortalDispatchKind.NotYetHandled, result.Kind);
        Assert.Equal($"아직 처리하지 않는 포털 메시지를 무시합니다: {type}", result.LogLine);
        Assert.Null(result.ResponsePayload);
    }

    // Scenario: PORTAL-001/S-40 처리를 붙이면 그 처리가 대신하고, 한 자리에 두 번 붙일 수 없다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-40")]
    public async Task Attach_Handler_ReplacesNotYetHandledAndRejectsSecondOrOwnedSlots()
    {
        var table = new PortalDispatchTable();
        var handler = new RecordingHandler();
        table.Attach("ldap_config_pull", handler);

        var result = await table.DispatchAsync(Parse("""{"messageType":"ldap_config_pull","data":{"a":1}}"""), Token);

        Assert.Equal(["""{"a":1}"""], handler.Contents);
        Assert.Equal(PortalDispatchKind.Handled, result.Kind);
        Assert.Null(result.LogLine);
        Assert.Throws<InvalidOperationException>(() => table.Attach("ldap_config_pull", new RecordingHandler()));
        foreach (var owned in new[] { "register", "heartbeat", "unregister", "health" })
        {
            Assert.Throws<InvalidOperationException>(() => table.Attach(owned, new RecordingHandler()));
        }
    }

    // Scenario: PORTAL-001/S-42 로그에 넣는 messageType은 다듬는다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-42")]
    [InlineData("a\nb", @"a\u000Ab")]
    [InlineData("x\u001Bz", @"x\u001Bz")]
    public async Task Dispatch_UnknownTypeWithControlChars_EscapesInLogLine(string type, string expectedText)
    {
        var result = await new PortalDispatchTable().DispatchAsync(new PortalMessage(type, "{}"), Token);

        Assert.Equal($"알 수 없는 포털 메시지를 무시합니다: {expectedText}", result.LogLine);
    }

    // Scenario: PORTAL-001/S-42 로그에 넣는 messageType은 다듬는다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-42")]
    public async Task Dispatch_UnknownTypeOver256Units_TruncatesWithEllipsis()
    {
        var result = await new PortalDispatchTable().DispatchAsync(new PortalMessage(new string('a', 300), "{}"), Token);

        Assert.Equal($"알 수 없는 포털 메시지를 무시합니다: {new string('a', 256)}…", result.LogLine);
    }

    // Scenario: PORTAL-001/S-76 포털 요청 예시 파일을 health 요청으로 읽는다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-76")]
    [InlineData("health-request.portal.json")]
    [InlineData("health-request-data.portal.json")]
    public async Task Dispatch_HealthRequestFixture_IsHealth(string fileName)
    {
        var message = Parse(PortalSamples.Fixture(fileName));

        var result = await new PortalDispatchTable().DispatchAsync(message, Token);

        Assert.Equal(PortalDispatchKind.Health, result.Kind);
    }

    private sealed class RecordingHandler : IPortalHandler
    {
        public List<string> Contents { get; } = [];

        public Task<string?> HandleAsync(string content, CancellationToken cancellationToken)
        {
            Contents.Add(content);
            return Task.FromResult<string?>(null);
        }
    }
}
