using System.Text.Json;
using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Wal;

/// <summary>
/// WAL 문서의 entry 객체 읽기(PIPE-001 4.2절 읽기 규칙). 키는 이름으로 찾고 모르는 키는 무시한다. 없는 칸은 이벤트 줄의 "없을 때" 값이다.
/// 형식이 틀린 값은 JsonElement가 던지는 예외로 알린다. WalDocument가 "문서 형식 오류"로 바꾼다.
/// </summary>
internal static class WalEntryReader
{
    public static LdapEventEntry Ldap(JsonElement entry)
    {
        var none = new LdapEventEntry();
        return new LdapEventEntry
        {
            Operation = RequiredText(entry, "Operation"),
            SourceIp = Text(entry, "SourceIp", none.SourceIp),
            SourcePort = Text(entry, "SourcePort", none.SourcePort),
            User = Text(entry, "User", none.User),
            Dn = Text(entry, "Dn", none.Dn),
            Filter = Text(entry, "Filter", none.Filter),
            Scope = Text(entry, "Scope", none.Scope),
            Oid = Text(entry, "Oid", none.Oid),
            Attributes = Texts(entry, "Attributes"),
            Action = Text(entry, "Action", none.Action),
            NewDn = Text(entry, "NewDn", none.NewDn),
            RequestValueSize = Long(entry, "RequestValueSize", none.RequestValueSize),
            MatchedRuleName = Text(entry, "MatchedRuleName", none.MatchedRuleName),
            Overrode = entry.TryGetProperty("Overrode", out var overrode) ? overrode.GetBoolean() : none.Overrode,
            RulesetHash = Text(entry, "RulesetHash", none.RulesetHash),
            ExemptedRuleIndex = Int(entry, "ExemptedRuleIndex", none.ExemptedRuleIndex),
            ExemptedRuleName = Text(entry, "ExemptedRuleName", none.ExemptedRuleName),
            InputLimit = Text(entry, "InputLimit", none.InputLimit),
            ConnectionsDropped = Long(entry, "ConnectionsDropped", none.ConnectionsDropped),
            EventsLost = Long(entry, "EventsLost", none.EventsLost),
            OtherLost = Long(entry, "OtherLost", none.OtherLost),
            DiagnosticsLost = Long(entry, "DiagnosticsLost", none.DiagnosticsLost),
            FaultsCaught = Long(entry, "FaultsCaught", none.FaultsCaught),
            NativeEventId = Long(entry, "NativeEventId", none.NativeEventId),
            Timestamp = Long(entry, "Timestamp", none.Timestamp),
            ConfigSequence = Long(entry, "ConfigSequence", none.ConfigSequence),
            DocumentHash = Text(entry, "DocumentHash", none.DocumentHash),
            RuleCount = Int(entry, "RuleCount", none.RuleCount),
            Reason = Text(entry, "Reason", none.Reason),
        };
    }

    public static RpcEventEntry Rpc(JsonElement entry)
    {
        var none = new RpcEventEntry();
        return new RpcEventEntry
        {
            Operation = RequiredText(entry, "Operation"),
            FunctionName = Text(entry, "FunctionName", none.FunctionName),
            ProcessId = Long(entry, "ProcessID", none.ProcessId),
            ProcessName = Text(entry, "ProcessName", none.ProcessName),
            Protocol = Text(entry, "Protocol", none.Protocol),
            Endpoint = Text(entry, "Endpoint", none.Endpoint),
            SourceAddress = Text(entry, "SourceAddress", none.SourceAddress),
            UuidString = Text(entry, "UuidString", none.UuidString),
            OpNum = Int(entry, "OpNum", none.OpNum),
            ClientName = Text(entry, "ClientName", none.ClientName),
            AuthnLevel = Long(entry, "AuthnLevel", none.AuthnLevel),
            AuthnSvc = Long(entry, "AuthnSvc", none.AuthnSvc),
            SrcPort = Text(entry, "SrcPort", none.SrcPort),
            DestAddress = Text(entry, "DestAddress", none.DestAddress),
            DstPort = Text(entry, "DstPort", none.DstPort),
            ClientSid = Text(entry, "ClientSID", none.ClientSid),
            User = Text(entry, "User", none.User),
            Action = Text(entry, "Action", none.Action),
            MatchedRuleName = Text(entry, "MatchedRuleName", none.MatchedRuleName),
            RulesetHash = Text(entry, "RulesetHash", none.RulesetHash),
            DocumentHash = Text(entry, "DocumentHash", none.DocumentHash),
            ConfigSequence = Long(entry, "ConfigSequence", none.ConfigSequence),
            RuleCount = Int(entry, "RuleCount", none.RuleCount),
            Reason = Text(entry, "Reason", none.Reason),
            ConnectionsDropped = Long(entry, "ConnectionsDropped", none.ConnectionsDropped),
            EventsLost = Long(entry, "EventsLost", none.EventsLost),
            OtherLost = Long(entry, "OtherLost", none.OtherLost),
            DiagnosticsLost = Long(entry, "DiagnosticsLost", none.DiagnosticsLost),
            FaultsCaught = Long(entry, "FaultsCaught", none.FaultsCaught),
            NativeEventId = Long(entry, "NativeEventId", none.NativeEventId),
            Timestamp = Long(entry, "Timestamp", none.Timestamp),
        };
    }

    public static string RequiredText(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : throw new FormatException(name);

    public static string Text(JsonElement owner, string name, string fallback) =>
        owner.TryGetProperty(name, out var value) ? value.GetString() ?? throw new FormatException(name) : fallback;

    public static long Long(JsonElement owner, string name, long fallback) =>
        owner.TryGetProperty(name, out var value) ? value.GetInt64() : fallback;

    public static int Int(JsonElement owner, string name, int fallback) =>
        owner.TryGetProperty(name, out var value) ? value.GetInt32() : fallback;

    private static IReadOnlyList<string> Texts(JsonElement owner, string name)
    {
        if (!owner.TryGetProperty(name, out var value))
        {
            return [];
        }

        return [.. value.EnumerateArray().Select(item => item.GetString() ?? throw new FormatException(name))];
    }
}
