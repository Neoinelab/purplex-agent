using System.Text;
using System.Text.Json.Nodes;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>
/// RPC 누적 수 보고 <c>dll_counters</c>(RPC-003 BR-74·BR-75)와 <c>protection_added</c> 읽기(BR-11).
/// 계약: <c>RpcEventEntry</c>에 long 속성 <c>ConnectionsDropped</c>, <c>EventsLost</c>, <c>OtherLost</c>, <c>DiagnosticsLost</c>,
/// <c>FaultsCaught</c>가 생긴다. <c>RpcOperationNumbers.Of("dll_counters")</c>는 518이다. 경고는 RPC 로그 묶음(<c>RpcLogGate</c>)의
/// 종류 하나를 써서 60초에 한 번으로 제한된다.
/// </summary>
public sealed class RpcDllCounterTests
{
    private const string WarningHead = "RPC DLL의 유실·오류 수가 늘었습니다";
    private const char Backslash = (char)0x5C;
    private static readonly RpcProcess Spooler = new("spoolsv.exe", 1234);
    private static readonly RpcProcess Lsass = new("lsass.exe", 712);

    public static TheoryData<string, string> BrokenSamples => new()
    {
        { "EventsLost 키를 뺌", "missing-EventsLost" },
        { "FaultsCaught를 -1로 바꿈", "negative-FaultsCaught" },
        { "OtherLost를 문자열 \"2\"로 바꿈", "string-OtherLost" },
        { "DiagnosticsLost를 1.5로 바꿈", "fraction-DiagnosticsLost" },
        { "ConnectionsDropped 키를 뺌", "missing-ConnectionsDropped" },
    };

    public static TheoryData<string, long, long[], string?> WarningCases => new()
    {
        { "spoolsv.exe", 1234, [0, 0, 0, 0, 0], null },
        {
            "spoolsv.exe", 1234, [0, 2, 0, 0, 0],
            "RPC DLL의 유실·오류 수가 늘었습니다 (프로세스 spoolsv.exe(1234), 이벤트 2, 그 밖 0, 진단 0, 잡은 오류 0)"
        },
        {
            "lsass.exe", 712, [0, 0, 1, 3, 4],
            "RPC DLL의 유실·오류 수가 늘었습니다 (프로세스 lsass.exe(712), 이벤트 0, 그 밖 1, 진단 3, 잡은 오류 4)"
        },
        { "spoolsv.exe", 1234, [5, 0, 0, 0, 0], null },
        { "spoolsv.exe", 1234, [0, 0, 0, 5, 0], "RPC DLL의 유실·오류 수가 늘었습니다 (프로세스 spoolsv.exe(1234), 이벤트 0, 그 밖 0, 진단 5, 잡은 오류 0)" },
    };

    // 줄바꿈은 6글자 \u000A로 바꾸고, 빈 이름은 ?, 300자는 앞 256자 뒤에 …를 붙인다(RPC-001 BR-54·BR-67).
    public static TheoryData<string, string> TidyCases => new()
    {
        { "x\n가짜 줄", "x" + Backslash + "u000A가짜 줄" },
        { string.Empty, "?" },
        { new string('a', 300), new string('a', 256) + "…" },
    };

    // Scenario: RPC-003/S-49 RPC 누적 수 보고 예시를 양쪽이 같게 만들고 읽는다
    [Fact]
    [Trait("Scenario", "RPC-003/S-49")]
    public void TryRead_DllCountersSample_YieldsOperationProcessAndFiveValuesFromFieldsTsv()
    {
        var line = Encoding.UTF8.GetBytes(ContractSamples.ReadText("rpc-event/dll-counters.jsonl"));
        var reader = new RpcEventLineReader(new ListAgentLog());

        var read = reader.TryRead(line, out var entry);

        Assert.True(read);
        Assert.Equal("dll_counters", entry!.Operation);
        Assert.Equal(1234, entry.ProcessId);
        Assert.Equal("spoolsv.exe", entry.ProcessName);
        Assert.Equal((0L, 120L, 2L, 0L, 1L), (entry.ConnectionsDropped, entry.EventsLost, entry.OtherLost, entry.DiagnosticsLost, entry.FaultsCaught));
        RpcFieldTable.AssertMatches(entry, "dll-counters");
    }

    // Scenario: RPC-003/S-52 에이전트는 RPC 누적 수 보고를 적용 보고가 아닌 관리 이벤트로 처리한다
    [Fact]
    [Trait("Scenario", "RPC-003/S-52")]
    public void Receive_DllCountersUnderExhaustedThrottle_QueuesEvent518WithoutStatusOrApplySetChange()
    {
        var queue = new EventMemoryQueue(1000);
        var flow = new RpcFlow(queue, maxPerSecond: 1);
        var document = new RpcPublishedDocument(3, "00c1a2b3d4e5f607", 2);
        flow.Tracker.DocumentWritten(document);
        flow.Receive(RpcEvents.ManagementLine("config_updated", Spooler, document), 1234);
        flow.Receive(RpcEvents.CallLine(1234), 1234);
        var reasonBefore = flow.Reasons.Get(StatusReasonSlot.RpcRulesNotApplied);

        flow.Receive(RpcEvents.CountersLine(Spooler, new DllCounterValues(0, 120, 2, 0, 1)), 1234);

        var counters = Assert.Single(queue.Snapshot(), item => item.EventNumber == 518);
        Assert.Null(counters.Status);
        Assert.Equal([Spooler], flow.Tracker.Applied);
        Assert.Empty(flow.Tracker.Rejected);
        Assert.Equal(reasonBefore, flow.Reasons.Get(StatusReasonSlot.RpcRulesNotApplied));
    }

    // Scenario: RPC-003/S-53 값이 잘못된 RPC 누적 수 보고 줄은 버린다
    [Theory]
    [Trait("Scenario", "RPC-003/S-53")]
    [MemberData(nameof(BrokenSamples))]
    public void Receive_DllCountersWithBadValue_DropsLineAndCountsReadFailure(string change, string defect)
    {
        var queue = new EventMemoryQueue(1000);
        var flow = new RpcFlow(queue);
        var line = BrokenCountersLine(defect);

        flow.Receive(line, RpcFieldTable.ProcessIdOf("dll-counters"));

        Assert.True(change.Length > 0);
        Assert.Equal(1, flow.Intake.FailedCount);
        Assert.Equal(0, queue.Count);
    }

    // Scenario: RPC-003/S-54 네 값 중 하나라도 0보다 크면 프로세스가 든 경고를 남긴다
    [Theory]
    [Trait("Scenario", "RPC-003/S-54")]
    [MemberData(nameof(WarningCases))]
    public void Receive_DllCounters_WarnsOnlyWhenOneOfFourValuesIsPositive(string name, long pid, long[] values, string? expected)
    {
        var flow = new RpcGatedFlow(new EventMemoryQueue(1000));
        var process = new RpcProcess(name, pid);

        flow.Receive(RpcEvents.CountersLine(process, Values(values)), (uint)pid);

        Assert.Equal(expected is null ? [] : [expected], CounterWarnings(flow));
        Assert.Equal(values[1] + values[2], flow.Counters.DllLosses.Total);
    }

    // Scenario: RPC-003/S-55 RPC 누적 수 경고는 프로세스가 달라도 60초에 한 줄로 묶인다
    [Fact]
    [Trait("Scenario", "RPC-003/S-55")]
    public void Receive_CountersFromDifferentProcessesWithinSixtySeconds_MergesIntoOneWarningWithSkippedCount()
    {
        var flow = new RpcGatedFlow(new EventMemoryQueue(1000));
        flow.Clock.SetSeconds(0);
        flow.Receive(RpcEvents.CountersLine(Spooler, new DllCounterValues(0, 2, 0, 0, 0)), 1234);
        flow.Clock.SetSeconds(10);
        flow.Receive(RpcEvents.CountersLine(new RpcProcess("dns.exe", 2000), new DllCounterValues(0, 1, 0, 0, 0)), 2000);
        flow.Clock.SetSeconds(20);
        flow.Receive(RpcEvents.CountersLine(new RpcProcess("svchost.exe", 900), new DllCounterValues(0, 0, 0, 1, 0)), 900);
        var warningsAfterTwenty = CounterWarnings(flow).Count;

        flow.Clock.SetSeconds(61);
        flow.Receive(RpcEvents.CountersLine(Lsass, new DllCounterValues(0, 1, 0, 0, 0)), 712);

        Assert.Equal(1, warningsAfterTwenty);
        Assert.Equal(
            "RPC DLL의 유실·오류 수가 늘었습니다 (프로세스 lsass.exe(712), 이벤트 1, 그 밖 0, 진단 0, 잡은 오류 0) (앞선 60초 동안 2건 더)",
            CounterWarnings(flow)[^1]);
    }

    // Scenario: RPC-003/S-60 RPC 누적 수 경고의 프로세스 이름은 다듬어서 적는다
    [Theory]
    [Trait("Scenario", "RPC-003/S-60")]
    [MemberData(nameof(TidyCases))]
    public void Receive_DllCountersWithUntidyName_WarnsWithTidiedNameOnOneLine(string name, string shown)
    {
        var flow = new RpcGatedFlow(new EventMemoryQueue(1000));

        flow.Receive(RpcEvents.CountersLine(new RpcProcess(name, 4321), new DllCounterValues(0, 1, 0, 0, 0)), 4321);

        var warning = Assert.Single(CounterWarnings(flow));
        Assert.Contains($"(프로세스 {shown}(4321), ", warning, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', warning);
        Assert.DoesNotContain('\r', warning);
    }

    // Scenario: RPC-003/S-59 에이전트는 RPC protection_added를 값과 관계없이 읽고 적용 판단을 바꾸지 않는다
    [Theory]
    [Trait("Scenario", "RPC-003/S-59")]
    [InlineData(3UL, "00c1a2b3d4e5f607", 2)]
    [InlineData(0UL, "", 0)]
    public void Receive_ProtectionAddedWithAnyValues_QueuesEvent514WithCurrentRuleCountAndKeepsApplyState(ulong sequence, string hash, int ruleCount)
    {
        var queue = new EventMemoryQueue(1000);
        var flow = new RpcFlow(queue);
        flow.Tracker.DocumentWritten(new RpcPublishedDocument(3, "00c1a2b3d4e5f607", 2));
        var reasonBefore = flow.Reasons.Get(StatusReasonSlot.RpcRulesNotApplied);

        flow.Receive(RpcEvents.ManagementLine("protection_added", Spooler, new RpcPublishedDocument(sequence, hash, ruleCount)), 1234);

        Assert.Equal(0, flow.Intake.FailedCount);
        var added = Assert.Single(queue.Snapshot(), item => item.EventNumber == 514);
        Assert.Equal(2, added.Status!.RuleCount);
        Assert.Empty(flow.Tracker.Applied);
        Assert.Empty(flow.Tracker.Rejected);
        Assert.Equal(reasonBefore, flow.Reasons.Get(StatusReasonSlot.RpcRulesNotApplied));
    }

    private static DllCounterValues Values(long[] v) => new(v[0], v[1], v[2], v[3], v[4]);

    private static List<string> CounterWarnings(RpcGatedFlow flow) =>
        flow.Log.Warnings.Where(message => message.StartsWith(WarningHead, StringComparison.Ordinal)).ToList();

    // contracts/rpc-event/dll-counters.jsonl을 읽어 키 하나만 바꾼 줄을 만든다.
    private static byte[] BrokenCountersLine(string defect)
    {
        var sample = (JsonObject)JsonNode.Parse(ContractSamples.ReadText("rpc-event/dll-counters.jsonl"))!;
        var parts = defect.Split('-', 2);
        switch (parts[0])
        {
            case "missing":
                sample.Remove(parts[1]);
                break;
            case "negative":
                sample[parts[1]] = -1;
                break;
            case "string":
                sample[parts[1]] = "2";
                break;
            default:
                sample[parts[1]] = 1.5;
                break;
        }

        return Encoding.UTF8.GetBytes(sample.ToJsonString());
    }
}
