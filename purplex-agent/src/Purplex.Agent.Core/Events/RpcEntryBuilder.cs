using System.Text.Json;

namespace Purplex.Agent.Core.Events;

/// <summary>JSON 객체에서 RPC 이벤트 항목을 만든다(RPC-001 BR-28). 읽지 못할 줄이면 JsonException을 던져 읽는 쪽이 버리게 한다.</summary>
internal static class RpcEntryBuilder
{
    private const long MaxProcessId = uint.MaxValue;
    private const long MaxOpNum = ushort.MaxValue;

    public static RpcEventEntry Build(EntryFields fields)
    {
        var operation = fields.RequiredText("Operation");
        var action = fields.RequiredText("Action");
        if (RpcOperationNumbers.Of(operation) == 0 || action is not ("Allowed" or "Blocked"))
        {
            throw new JsonException("RPC 파이프에서 모르는 Operation 또는 Action");
        }

        var counters = operation == "dll_counters";
        return new RpcEventEntry
        {
            Operation = operation,
            Action = action,
            ProcessId = Bounded(fields.RequiredNumber("ProcessID"), 1, MaxProcessId),
            NativeEventId = fields.RequiredNumber("NativeEventId"),
            Timestamp = fields.RequiredNumber("Timestamp"),
            ProcessName = fields.Text("ProcessName"),
            User = fields.Text("User"),
            FunctionName = fields.Text("FunctionName"),
            Protocol = fields.Text("Protocol"),
            Endpoint = fields.Text("Endpoint"),
            SourceAddress = fields.Text("SourceAddress"),
            UuidString = fields.Text("UuidString"),
            OpNum = OpNumOf(operation, fields),
            ClientName = fields.Text("ClientName"),
            AuthnLevel = fields.Has("AuthnLevel") ? fields.Number("AuthnLevel") : -1,
            AuthnSvc = fields.Has("AuthnSvc") ? fields.Number("AuthnSvc") : -1,
            SrcPort = fields.Text("SrcPort"),
            DestAddress = fields.Text("DestAddress"),
            DstPort = fields.Text("DstPort"),
            ClientSid = fields.Text("ClientSID"),
            MatchedRuleName = fields.Text("MatchedRuleName"),
            RulesetHash = fields.Text("RulesetHash"),
            DocumentHash = fields.Text("DocumentHash"),
            ConfigSequence = SequenceOf(operation, fields),
            RuleCount = (int)fields.Number("RuleCount"),
            Reason = fields.Text("Reason"),
            ConnectionsDropped = counters ? fields.RequiredCount("ConnectionsDropped") : 0,
            EventsLost = counters ? fields.RequiredCount("EventsLost") : 0,
            OtherLost = counters ? fields.RequiredCount("OtherLost") : 0,
            DiagnosticsLost = counters ? fields.RequiredCount("DiagnosticsLost") : 0,
            FaultsCaught = counters ? fields.RequiredCount("FaultsCaught") : 0,
        };
    }

    private static int OpNumOf(string operation, EntryFields fields)
    {
        var present = fields.Has("OpNum");
        if (operation == "call" && !present)
        {
            throw new JsonException("call 줄에 OpNum이 없습니다");
        }

        return present ? (int)Bounded(fields.Number("OpNum"), 0, MaxOpNum) : 0;
    }

    private static long SequenceOf(string operation, EntryFields fields) =>
        operation is "config_updated" or "config_rejected" ? fields.RequiredNumber("ConfigSequence") : fields.Number("ConfigSequence");

    private static long Bounded(long value, long minimum, long maximum) =>
        value >= minimum && value <= maximum ? value : throw new JsonException("이벤트 줄의 숫자가 허용 범위를 벗어났습니다");
}
