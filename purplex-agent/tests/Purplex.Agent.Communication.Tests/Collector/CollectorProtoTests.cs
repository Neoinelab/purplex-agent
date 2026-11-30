using Google.Protobuf;
using Google.Protobuf.Reflection;
using Purplex.Agent.Communication.Collector;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Collector;
using Purplex.Agent.Grpc;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>빌드한 메시지 정의와 호출 경로가 규격 파일·번호 표와 같고, 보낼 값이 번호를 섞지 않고 메시지로 옮겨지는지(COLL-001 BR-9~BR-17).</summary>
public sealed class CollectorProtoTests
{
    private static readonly FileDescriptorProto File = FileDescriptorProto.Parser.ParseFrom(LdapEvent.Descriptor.File.SerializedData);

    private static string TypeOf(FieldDescriptor field) => field.FieldType switch
    {
        FieldType.String => "string",
        FieldType.Int32 => "int32",
        FieldType.Int64 => "int64",
        FieldType.Message => field.MessageType.FullName,
        var other => other.ToString(),
    };

    private static DescriptorProto MessageProto(string name) => File.MessageType.Single(message => message.Name == name);

    // Scenario: COLL-001/S-06 빌드한 메시지 정의는 field-numbers.tsv와 같다
    [Theory]
    [Trait("Scenario", "COLL-001/S-06")]
    [InlineData("LdapEvent")]
    [InlineData("RpcEvent")]
    [InlineData("IngestSummary")]
    [InlineData("ClusterMembersRequest")]
    [InlineData("CollectorMember")]
    [InlineData("ClusterMembersReply")]
    public void Descriptor_EachMessage_MatchesFieldNumberTable(string message)
    {
        var descriptor = LdapEvent.Descriptor.File.MessageTypes.Single(type => type.Name == message);

        var built = descriptor.Fields.InFieldNumberOrder().Select(field => $"{field.Name} {field.FieldNumber} {TypeOf(field)} {(field.IsRepeated ? "repeated" : "single")}");

        var table = CollectorSamples.FieldsOf(message).OrderBy(row => row.Number).Select(row => $"{row.Name} {row.Number} {row.Type} {(row.Repeated ? "repeated" : "single")}");
        Assert.Equal(table, built);
    }

    // Scenario: COLL-001/S-06 빌드한 메시지 정의는 field-numbers.tsv와 같다
    [Fact]
    [Trait("Scenario", "COLL-001/S-06")]
    public void Descriptor_ReservedNumbersAndNames_MatchTable()
    {
        var ldap = MessageProto("LdapEvent");
        var rpc = MessageProto("RpcEvent");

        Assert.Contains(ldap.ReservedRange, range => range.Start == 30 && range.End == 31);
        Assert.Contains("matched_rule_json", ldap.ReservedName);
        Assert.Equal([10, 16, 24], rpc.ReservedRange.Where(range => range.End == range.Start + 1).Select(range => range.Start).Order());
        var reserved = CollectorSamples.FieldNumbers().Where(row => row.Reserved).Select(row => $"{row.Message} {row.ReservedValue}");
        Assert.Equal(["LdapEvent 30", "LdapEvent matched_rule_json", "RpcEvent 10", "RpcEvent 16", "RpcEvent 24"], reserved);
    }

    // Scenario: COLL-001/S-07 세 호출의 경로와 방식
    [Theory]
    [Trait("Scenario", "COLL-001/S-07")]
    [InlineData("LdapEventCollector", "IngestEvents", "/purplex.collector.v1.LdapEventCollector/IngestEvents", true)]
    [InlineData("RpcEventCollector", "IngestRpcEvents", "/purplex.collector.v1.RpcEventCollector/IngestRpcEvents", true)]
    [InlineData("AgentClusterService", "GetClusterMembers", "/purplex.collector.v1.AgentClusterService/GetClusterMembers", false)]
    public void Descriptor_Service_HasPathAndCallShape(string service, string method, string path, bool clientStreaming)
    {
        var descriptor = LdapEvent.Descriptor.File.Services.Single(item => item.Name == service).Methods.Single(item => item.Name == method);

        Assert.Equal(path, $"/{descriptor.Service.FullName}/{descriptor.Name}");
        Assert.Equal(clientStreaming, descriptor.IsClientStreaming);
        Assert.False(descriptor.IsServerStreaming);
        Assert.Equal("Purplex.Agent.Grpc", typeof(LdapEvent).Namespace);
        Assert.Equal("Purplex.Agent.Grpc", descriptor.InputType.ClrType.Namespace);
    }

    // Scenario: COLL-001/S-08 LDAP 차단 검색을 enriched로 바꾼다
    [Fact]
    [Trait("Scenario", "COLL-001/S-08")]
    public void ToWire_SearchBlockedEnriched_MatchesExampleAndHasNoField30()
    {
        var values = new CollectorMessageBuilder(CollectorOutputMode.Enriched, CollectorSamples.AgentIp).Build(CollectorSamples.Ldap("search-blocked"));

        var bytes = CollectorMessageWire.ToWire(values).ToByteArray();

        var message = LdapEvent.Parser.ParseFrom(bytes);
        CollectorSamples.AssertMatches("ldap-search-blocked", number => WireText.Render(message, number));
        Assert.DoesNotContain(30, WireText.FieldNumbersIn(bytes));
        Assert.Null(LdapEvent.Descriptor.FindFieldByNumber(30));
    }

    // Scenario: COLL-001/S-11 RPC 이벤트를 바꾼다
    [Theory]
    [Trait("Scenario", "COLL-001/S-11")]
    [InlineData("call-blocked-tcp", CollectorOutputMode.Enriched, "rpc-call-blocked-tcp")]
    [InlineData("call-blocked-tcp", CollectorOutputMode.Raw, "rpc-call-blocked-tcp")]
    [InlineData("call-ipv6", CollectorOutputMode.Enriched, "rpc-call-ipv6")]
    [InlineData("dll-counters", CollectorOutputMode.Enriched, "rpc-dll-counters")]
    public void ToWire_RpcSample_MatchesExample(string input, CollectorOutputMode mode, string expected)
    {
        var values = new CollectorMessageBuilder(mode, CollectorSamples.AgentIp).Build(CollectorSamples.Rpc(input));

        var bytes = CollectorMessageWire.ToWire(values).ToByteArray();

        var message = RpcEvent.Parser.ParseFrom(bytes);
        CollectorSamples.AssertMatches(expected, number => WireText.Render(message, number));
    }
}
