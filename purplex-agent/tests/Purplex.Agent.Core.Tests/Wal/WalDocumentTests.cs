using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Enrichment;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Collector;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>WAL 문서 쓰기·읽기와 contracts/event-wal/ 예시(PIPE-001 4.2·4.9절, BR-4·BR-16).</summary>
public sealed class WalDocumentTests
{
    /// <summary>4.9절 표의 입력: 예시 이름 → contracts 줄을 읽어 정규화하고 표의 상태·보강 값을 붙인 이벤트.</summary>
    public static NormalizedEvent Input(string example) => example switch
    {
        "ldap-search-blocked.wal.json" => Mark(CollectorSamples.Ldap("search-blocked")),
        "ldap-add-allowed-ad.wal.json" => Mark(CollectorSamples.Ldap("add-allowed")) with { Directory = new DirectoryDetails("user", null) },
        "ldap-protection-added.wal.json" => Mark(CollectorSamples.Ldap("protection-added")) with { Status = new StatusAttachment(2, 30, 5, 1) },
        "rpc-call-blocked-tcp.wal.json" => Mark(CollectorSamples.Rpc("call-blocked-tcp")),
        "rpc-dll-counters.wal.json" => Mark(CollectorSamples.Rpc("dll-counters")),
        _ => throw new ArgumentOutOfRangeException(nameof(example)),
    };

    private static NormalizedEvent Mark(NormalizedEvent item) => item with { MessageId = WalSamples.MessageId };

    private static byte[] Example(string example) => Encoding.UTF8.GetBytes(ContractSamples.ReadText($"event-wal/{example}"));

    // 목록 값은 record 비교로 같지 않으므로 칸 전체를 JSON 글자로 바꿔 비교한다.
    private static string Fields(object? value) => JsonSerializer.Serialize(value);

    // Scenario: PIPE-001/S-03 raw 모드에서도 WAL 문서에는 message_id를 남긴다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-03")]
    public void Write_RawModeEvent_KeepsMessageIdInDocumentOnly()
    {
        var queue = new EventMemoryQueue(10);
        new LdapFlow(queue, new ManualTimeProvider()).Receive(LdapEvents.SearchLine("DC=corp,DC=example"));
        var item = Assert.Single(queue.Snapshot());

        var message = new CollectorMessageBuilder(CollectorOutputMode.Raw, CollectorSamples.AgentIp).Build(item);
        var document = JsonDocument.Parse(WalDocument.Write(item)).RootElement;

        Assert.Equal(string.Empty, message.Text(1));
        var stored = document.GetProperty("messageId").GetString()!;
        Assert.Equal(item.MessageId, stored);
        Assert.Equal(36, stored.Length);
        Assert.True(CollectorSamples.IsUuidV4(stored), $"UUID 버전 4가 아님: '{stored}'");
    }

    // Scenario: PIPE-001/S-04 예시 이벤트를 WAL 문서로 쓰면 예시 파일과 바이트가 같다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-04")]
    [InlineData("ldap-search-blocked.wal.json")]
    [InlineData("ldap-add-allowed-ad.wal.json")]
    [InlineData("ldap-protection-added.wal.json")]
    [InlineData("rpc-call-blocked-tcp.wal.json")]
    [InlineData("rpc-dll-counters.wal.json")]
    public void Write_ContractEvent_MatchesExampleBytes(string example)
    {
        var item = Input(example);

        var bytes = WalDocument.Write(item);

        Assert.Equal(ContractSamples.ReadText($"event-wal/{example}"), Encoding.UTF8.GetString(bytes));
        Assert.Equal(Example(example), bytes);
    }

    // Scenario: PIPE-001/S-05 예시 WAL 문서를 읽으면 원래 이벤트와 같은 값이 된다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-05")]
    [InlineData("ldap-search-blocked.wal.json", false)]
    [InlineData("ldap-add-allowed-ad.wal.json", false)]
    [InlineData("ldap-protection-added.wal.json", false)]
    [InlineData("rpc-call-blocked-tcp.wal.json", false)]
    [InlineData("rpc-dll-counters.wal.json", false)]
    [InlineData("ldap-search-blocked.wal.json", true)]
    [InlineData("rpc-dll-counters.wal.json", true)]
    public void Read_ContractDocument_GivesOriginalEventValues(string example, bool extraKey)
    {
        var expected = Input(example);
        var text = ContractSamples.ReadText($"event-wal/{example}");
        var document = extraKey ? text[..^1] + ",\"extra\":1}" : text;

        var read = WalDocument.Read(Encoding.UTF8.GetBytes(document), expected.Origin);

        Assert.Null(read.Failure);
        var actual = read.Event!;
        Assert.Equal(expected.Origin, actual.Origin);
        Assert.Equal(expected.MessageId, actual.MessageId);
        Assert.Equal(expected.AgentId, actual.AgentId);
        Assert.Equal(expected.EventNumber, actual.EventNumber);
        Assert.Equal(expected.Verdict, actual.Verdict);
        Assert.Equal(Fields(expected.Source), Fields(actual.Source));
        Assert.Equal(Fields(expected.RpcSource), Fields(actual.RpcSource));
        Assert.Equal(expected.Status, actual.Status);
        Assert.Equal(expected.Directory, actual.Directory);
    }
}
