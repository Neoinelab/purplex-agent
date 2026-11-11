using System.Globalization;
using System.Text;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>
/// RPC 이벤트 줄 읽기(RPC-001 BR-28). 계약: <c>RpcEventLineReader(IAgentLog)</c>(Core.Events)가
/// <c>bool TryRead(ReadOnlySpan&lt;byte&gt;, out RpcEventEntry?)</c>와 <c>long FailedCount</c>를 가진다.
/// </summary>
public sealed class RpcEventLineReaderTests
{
    // Scenario: RPC-001/S-20 읽지 못한 RPC 줄은 버리고 내용은 로그에 남기지 않는다
    [Theory]
    [Trait("Scenario", "RPC-001/S-20")]
    [InlineData("truncated")]
    [InlineData("bad-utf8")]
    [InlineData("operation-search")]
    [InlineData("no-operation")]
    [InlineData("no-processid")]
    [InlineData("no-opnum")]
    [InlineData("update-without-sequence")]
    [InlineData("processid-zero")]
    [InlineData("processid-too-big")]
    [InlineData("opnum-too-big")]
    [InlineData("authnlevel-string")]
    public void TryRead_UnreadableLine_IsDroppedAndOnlyLengthIsLogged(string defect)
    {
        var log = new ListAgentLog();
        var reader = new RpcEventLineReader(log);
        var line = BrokenLine(defect);

        var read = reader.TryRead(line, out var entry);

        Assert.False(read);
        Assert.Null(entry);
        Assert.Equal(1, reader.FailedCount);
        Assert.Contains(log.Warnings, message => message.Contains(line.Length.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));
        Assert.DoesNotContain(log.All, message => message.Contains("PRIVATE", StringComparison.Ordinal));
    }

    // Scenario: RPC-001/S-21 표에 없는 키는 무시하고 줄을 받는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-21")]
    public void TryRead_SampleWithExtraKey_IsAcceptedWithTsvValues()
    {
        var text = ContractSamples.ReadText("rpc-event/call-blocked-tcp.jsonl");
        var line = Encoding.UTF8.GetBytes(text[..^1] + ",\"FutureKey\":\"x\"}");
        var reader = new RpcEventLineReader(new ListAgentLog());

        var read = reader.TryRead(line, out var entry);

        Assert.True(read);
        Assert.Equal(0, reader.FailedCount);
        RpcFieldTable.AssertMatches(entry!, "call-blocked-tcp");
    }

    // Scenario: RPC-001/S-16 RPC 이벤트 예시 파일을 양쪽이 같게 만들고 읽는다
    [Theory]
    [Trait("Scenario", "RPC-001/S-16")]
    [InlineData("call-blocked-tcp")]
    [InlineData("call-allowed-np")]
    [InlineData("call-ipv6")]
    [InlineData("call-minimal")]
    [InlineData("protection-added")]
    [InlineData("protection-removed")]
    [InlineData("config-updated")]
    [InlineData("config-rejected")]
    [InlineData("escape")]
    public void TryRead_ContractSampleLine_YieldsTheValuesListedInFieldsTsv(string id)
    {
        var line = Encoding.UTF8.GetBytes(ContractSamples.ReadText($"rpc-event/{id}.jsonl"));
        var reader = new RpcEventLineReader(new ListAgentLog());

        var read = reader.TryRead(line, out var entry);

        Assert.True(read);
        RpcFieldTable.AssertMatches(entry!, id);
    }

    private static byte[] BrokenLine(string defect)
    {
        var call = RpcEvents.CallFields();
        call["ClientName"] = "PRIVATE";
        switch (defect)
        {
            case "truncated":
                return Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(RpcEvents.Serialize(call))[..^1]);
            case "bad-utf8":
                return [.. Encoding.UTF8.GetBytes("{\"Operation\":\"call\",\"ClientName\":\"PRIVATE"), 0xC3, 0x28, .. "\"}"u8.ToArray()];
            case "operation-search":
                call["Operation"] = "search";
                break;
            case "no-operation":
                call.Remove("Operation");
                break;
            case "no-processid":
                call.Remove("ProcessID");
                break;
            case "no-opnum":
                call.Remove("OpNum");
                break;
            case "update-without-sequence":
                return RpcEvents.Serialize(new Dictionary<string, object>
                {
                    ["Operation"] = "config_updated",
                    ["User"] = "SYSTEM",
                    ["Action"] = "Allowed",
                    ["ProcessID"] = 1234,
                    ["ProcessName"] = "PRIVATE",
                    ["NativeEventId"] = 1L,
                    ["Timestamp"] = 2L,
                });
            case "processid-zero":
                call["ProcessID"] = 0;
                break;
            case "processid-too-big":
                call["ProcessID"] = 4294967296L;
                break;
            case "opnum-too-big":
                call["OpNum"] = 65536;
                break;
            default:
                call["AuthnLevel"] = "6";
                break;
        }

        return RpcEvents.Serialize(call);
    }
}
