using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Wal;

/// <summary>WAL 문서의 entry 객체 쓰기(PIPE-001 4.2절). 키 이름·순서는 DLL 이벤트 줄과 같고, 기본값인 칸도 모두 쓴다.</summary>
internal static class WalEntryWriter
{
    public static void Write(WalJsonBuilder json, LdapEventEntry entry)
    {
        json.StartObject("entry");
        json.Text("Operation", entry.Operation);
        json.Text("SourceIp", entry.SourceIp);
        json.Text("SourcePort", entry.SourcePort);
        json.Text("User", entry.User);
        json.Text("Dn", entry.Dn);
        json.Text("Filter", entry.Filter);
        json.Text("Scope", entry.Scope);
        json.Text("Oid", entry.Oid);
        json.Texts("Attributes", entry.Attributes);
        json.Text("Action", entry.Action);
        json.Text("NewDn", entry.NewDn);
        json.Number("RequestValueSize", entry.RequestValueSize);
        json.Text("MatchedRuleName", entry.MatchedRuleName);
        json.Flag("Overrode", entry.Overrode);
        json.Text("RulesetHash", entry.RulesetHash);
        json.Number("ExemptedRuleIndex", entry.ExemptedRuleIndex);
        json.Text("ExemptedRuleName", entry.ExemptedRuleName);
        json.Text("InputLimit", entry.InputLimit);
        json.Number("ConnectionsDropped", entry.ConnectionsDropped);
        json.Number("EventsLost", entry.EventsLost);
        json.Number("OtherLost", entry.OtherLost);
        json.Number("DiagnosticsLost", entry.DiagnosticsLost);
        json.Number("FaultsCaught", entry.FaultsCaught);
        json.Number("NativeEventId", entry.NativeEventId);
        json.Number("Timestamp", entry.Timestamp);
        json.Number("ConfigSequence", entry.ConfigSequence);
        json.Text("DocumentHash", entry.DocumentHash);
        json.Number("RuleCount", entry.RuleCount);
        json.Text("Reason", entry.Reason);
        json.EndObject();
    }

    public static void Write(WalJsonBuilder json, RpcEventEntry entry)
    {
        json.StartObject("entry");
        json.Text("Operation", entry.Operation);
        json.Text("FunctionName", entry.FunctionName);
        json.Number("ProcessID", entry.ProcessId);
        json.Text("ProcessName", entry.ProcessName);
        json.Text("Protocol", entry.Protocol);
        json.Text("Endpoint", entry.Endpoint);
        json.Text("SourceAddress", entry.SourceAddress);
        json.Text("UuidString", entry.UuidString);
        json.Number("OpNum", entry.OpNum);
        json.Text("ClientName", entry.ClientName);
        json.Number("AuthnLevel", entry.AuthnLevel);
        json.Number("AuthnSvc", entry.AuthnSvc);
        json.Text("SrcPort", entry.SrcPort);
        json.Text("DestAddress", entry.DestAddress);
        json.Text("DstPort", entry.DstPort);
        json.Text("ClientSID", entry.ClientSid);
        json.Text("User", entry.User);
        json.Text("Action", entry.Action);
        json.Text("MatchedRuleName", entry.MatchedRuleName);
        json.Text("RulesetHash", entry.RulesetHash);
        json.Text("DocumentHash", entry.DocumentHash);
        json.Number("ConfigSequence", entry.ConfigSequence);
        json.Number("RuleCount", entry.RuleCount);
        json.Text("Reason", entry.Reason);
        json.Number("ConnectionsDropped", entry.ConnectionsDropped);
        json.Number("EventsLost", entry.EventsLost);
        json.Number("OtherLost", entry.OtherLost);
        json.Number("DiagnosticsLost", entry.DiagnosticsLost);
        json.Number("FaultsCaught", entry.FaultsCaught);
        json.Number("NativeEventId", entry.NativeEventId);
        json.Number("Timestamp", entry.Timestamp);
        json.EndObject();
    }
}
