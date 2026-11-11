using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>이벤트 줄(NDJSON 한 줄)과 읽은 이벤트를 만드는 테스트 지원 코드. 키 이름은 스펙 4.4절과 같다.</summary>
internal static class LdapEvents
{
    private static readonly JsonSerializerOptions Relaxed = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static byte[] SearchLine(string dn = "", string filter = "", string rulesetHash = "", long id = 1) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(
            new Dictionary<string, object>
            {
                ["Operation"] = "search",
                ["Dn"] = dn,
                ["Filter"] = filter,
                ["Action"] = "Allowed",
                ["RulesetHash"] = rulesetHash,
                ["NativeEventId"] = id,
                ["Timestamp"] = 1700000000000L + id,
            },
            Relaxed));

    public static byte[] ManagementLine(string operation, long sequence = 1, string documentHash = "", string rulesetHash = "", int ruleCount = 0, string reason = "")
    {
        var fields = new Dictionary<string, object>
        {
            ["Operation"] = operation,
            ["User"] = "SYSTEM",
            ["Action"] = "Allowed",
        };
        if (operation is "config_updated" or "protection_added")
        {
            fields["ConfigSequence"] = sequence;
            fields["DocumentHash"] = documentHash;
            fields["RulesetHash"] = rulesetHash;
            fields["RuleCount"] = ruleCount;
        }
        else if (operation == "config_rejected")
        {
            fields["ConfigSequence"] = sequence;
            fields["DocumentHash"] = documentHash;
            fields["Reason"] = reason;
        }
        else
        {
            fields["Reason"] = reason;
        }

        fields["NativeEventId"] = 1L;
        fields["Timestamp"] = 1700000000000L;
        return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(fields, Relaxed));
    }

    /// <summary>관리 이벤트 dll_counters 줄. 값 다섯 개는 (연결 기록, 이벤트, 그 밖, 진단, 잡은 오류) 순서다.</summary>
    public static byte[] CountersLine(long dropped, long events, long other, long diagnostics, long faults) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(
            new Dictionary<string, object>
            {
                ["Operation"] = "dll_counters",
                ["User"] = "SYSTEM",
                ["Action"] = "Allowed",
                ["ConnectionsDropped"] = dropped,
                ["EventsLost"] = events,
                ["OtherLost"] = other,
                ["DiagnosticsLost"] = diagnostics,
                ["FaultsCaught"] = faults,
                ["NativeEventId"] = 42L,
                ["Timestamp"] = 1700000060000L,
            },
            Relaxed));

    public static LdapEventEntry Search(string dn = "", long id = 1, string rulesetHash = "") => new()
    {
        Operation = "search",
        Dn = dn,
        Action = "Allowed",
        RulesetHash = rulesetHash,
        NativeEventId = id,
        Timestamp = 1700000000000L + id,
    };

    public static LdapEventEntry ConfigUpdated(long sequence, string documentHash, string rulesetHash, int ruleCount) => new()
    {
        Operation = "config_updated",
        User = "SYSTEM",
        Action = "Allowed",
        ConfigSequence = sequence,
        DocumentHash = documentHash,
        RulesetHash = rulesetHash,
        RuleCount = ruleCount,
        NativeEventId = 1,
        Timestamp = 1700000000000L,
    };

    public static LdapEventEntry ConfigRejected(long sequence, string documentHash, string reason) => new()
    {
        Operation = "config_rejected",
        User = "SYSTEM",
        Action = "Allowed",
        ConfigSequence = sequence,
        DocumentHash = documentHash,
        Reason = reason,
        NativeEventId = 1,
        Timestamp = 1700000000000L,
    };

    public static NormalizedEvent Normalized(string dn = "", long id = 1) => EventNormalizer.Normalize(Search(dn, id), "agent-1");
}
