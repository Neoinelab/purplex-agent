using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>RPC 이벤트 줄(NDJSON 한 줄)과 읽은 이벤트를 만드는 테스트 지원 코드. 키 이름과 순서는 RPC-001 스펙 4.3·4.4절과 같다. 다른 테스트 프로젝트도 링크해서 쓴다.</summary>
internal static class RpcEvents
{
    public const uint DefaultProcessId = 1234;

    private static readonly JsonSerializerOptions Relaxed = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static byte[] Serialize(Dictionary<string, object> fields) => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(fields, Relaxed));

    /// <summary>일반 이벤트(call)의 21개 키를 정해진 순서로 가진 값 모음. 시험이 키를 지우거나 바꾼 뒤 <see cref="Serialize"/>로 줄을 만든다.</summary>
    public static Dictionary<string, object> CallFields(uint processId = DefaultProcessId, string rulesetHash = "") => new()
    {
        ["Operation"] = "call",
        ["FunctionName"] = "NdrServerCallAll",
        ["ProcessID"] = processId,
        ["ProcessName"] = "lsass.exe",
        ["Protocol"] = "ncacn_ip_tcp",
        ["Endpoint"] = "49667",
        ["SourceAddress"] = "10.0.0.9",
        ["UuidString"] = "e3514235-4b06-11d1-ab04-00c04fc2dcd2",
        ["OpNum"] = 3,
        ["ClientName"] = "CORP\\alice",
        ["AuthnLevel"] = 6,
        ["AuthnSvc"] = 10,
        ["SrcPort"] = "50123",
        ["DestAddress"] = "10.0.0.5",
        ["DstPort"] = "49667",
        ["ClientSID"] = "S-1-5-21-1-2-3-1105",
        ["Action"] = "Blocked",
        ["MatchedRuleName"] = "DCSync 차단",
        ["RulesetHash"] = rulesetHash,
        ["NativeEventId"] = 1L,
        ["Timestamp"] = 1700000000000L,
    };

    public static byte[] CallLine(uint processId = DefaultProcessId, string rulesetHash = "") => Serialize(CallFields(processId, rulesetHash));

    /// <summary>관리 이벤트 줄. config_updated와 protection_added는 해시 두 개와 규칙 수, config_rejected는 이유를 싣는다(4.4절).</summary>
    public static byte[] ManagementLine(string operation, RpcProcess process, RpcPublishedDocument document) =>
        Serialize(ManagementFields(operation, process, document));

    public static RpcEventEntry Updated(RpcProcess process, RpcPublishedDocument document) => new()
    {
        Operation = "config_updated",
        User = "SYSTEM",
        Action = "Allowed",
        ProcessId = process.ProcessId,
        ProcessName = process.Name,
        ConfigSequence = (long)document.Sequence,
        DocumentHash = document.Hash,
        RulesetHash = document.Hash,
        RuleCount = document.RuleCount,
        NativeEventId = 1,
        Timestamp = 1700000000000L,
    };

    public static RpcEventEntry Rejected(RpcProcess process, RpcPublishedDocument document, string reason) => new()
    {
        Operation = "config_rejected",
        User = "SYSTEM",
        Action = "Allowed",
        ProcessId = process.ProcessId,
        ProcessName = process.Name,
        ConfigSequence = (long)document.Sequence,
        DocumentHash = document.Hash,
        Reason = reason,
        NativeEventId = 1,
        Timestamp = 1700000000000L,
    };

    public static RpcEventEntry Removed(RpcProcess process, string reason = "") => new()
    {
        Reason = reason,
        Operation = "protection_removed",
        User = "SYSTEM",
        Action = "Allowed",
        ProcessId = process.ProcessId,
        ProcessName = process.Name,
        NativeEventId = 1,
        Timestamp = 1700000000000L,
    };

    public static RpcEventEntry Call(string action = "Blocked") => new()
    {
        Operation = "call",
        ProcessId = DefaultProcessId,
        ProcessName = "lsass.exe",
        OpNum = 3,
        Action = action,
        NativeEventId = 1,
        Timestamp = 1700000000000L,
    };

    /// <summary>
    /// RPC <c>dll_counters</c> 관리 이벤트 줄(RPC-003 4.2절). 키 순서는
    /// Operation, User, Action, ProcessID, ProcessName, 다섯 값, NativeEventId, Timestamp이다.
    /// </summary>
    public static byte[] CountersLine(RpcProcess process, DllCounterValues values) => Serialize(new Dictionary<string, object>
    {
        ["Operation"] = "dll_counters",
        ["User"] = "SYSTEM",
        ["Action"] = "Allowed",
        ["ProcessID"] = process.ProcessId,
        ["ProcessName"] = process.Name,
        ["ConnectionsDropped"] = values.ConnectionsDropped,
        ["EventsLost"] = values.EventsLost,
        ["OtherLost"] = values.OtherLost,
        ["DiagnosticsLost"] = values.DiagnosticsLost,
        ["FaultsCaught"] = values.FaultsCaught,
        ["NativeEventId"] = 42L,
        ["Timestamp"] = 1700000060000L,
    });

    private static Dictionary<string, object> ManagementFields(string operation, RpcProcess process, RpcPublishedDocument document)
    {
        var fields = new Dictionary<string, object>
        {
            ["Operation"] = operation,
            ["User"] = "SYSTEM",
            ["Action"] = "Allowed",
            ["ProcessID"] = process.ProcessId,
            ["ProcessName"] = process.Name,
        };
        if (operation is "config_updated" or "protection_added")
        {
            fields["ConfigSequence"] = document.Sequence;
            fields["DocumentHash"] = document.Hash;
            fields["RulesetHash"] = document.Hash;
            fields["RuleCount"] = document.RuleCount;
        }
        else if (operation == "config_rejected")
        {
            fields["ConfigSequence"] = document.Sequence;
            fields["DocumentHash"] = document.Hash;
            fields["Reason"] = "거부 이유";
        }
        else
        {
            fields["Reason"] = string.Empty;
        }

        fields["NativeEventId"] = 1L;
        fields["Timestamp"] = 1700000000000L;
        return fields;
    }
}

/// <summary>dll_counters의 다섯 값(ConnectionsDropped, EventsLost, OtherLost, DiagnosticsLost, FaultsCaught).</summary>
internal sealed record DllCounterValues(long ConnectionsDropped, long EventsLost, long OtherLost, long DiagnosticsLost, long FaultsCaught);
