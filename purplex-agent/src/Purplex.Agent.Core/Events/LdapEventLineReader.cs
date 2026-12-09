using System.Text.Json;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// NDJSON 한 줄을 LDAP 이벤트로 읽는다. 읽는 흐름은 RPC와 공통이고 여기서는 LDAP 줄의 규칙만 가진다.
/// 예전 DLL이 보내는 MatchedRuleJson 키는 읽지 않는다. 그 줄을 버리면 재부팅 전까지 LDAP 이벤트를 모두 잃기 때문이다(COLL-001 BR-4).
/// </summary>
public sealed class LdapEventLineReader
{
    private readonly EventLineParser<LdapEventEntry> _parser;

    public LdapEventLineReader(IAgentLog log)
    {
        _parser = new EventLineParser<LdapEventEntry>(log, Build);
    }

    public long FailedCount => _parser.FailedCount;

    public bool TryRead(ReadOnlySpan<byte> line, out LdapEventEntry? entry) => _parser.TryRead(line, out entry);

    private static LdapEventEntry Build(EntryFields fields)
    {
        var operation = fields.RequiredText("Operation");
        var action = fields.RequiredText("Action");
        if (!EventOperations.IsKnown(operation) || action is not ("Allowed" or "Blocked"))
        {
            throw new JsonException("알 수 없는 Operation 또는 Action");
        }

        var counters = operation == "dll_counters";
        return new LdapEventEntry
        {
            ConnectionsDropped = counters ? fields.RequiredCount("ConnectionsDropped") : 0,
            EventsLost = counters ? fields.RequiredCount("EventsLost") : 0,
            OtherLost = counters ? fields.RequiredCount("OtherLost") : 0,
            DiagnosticsLost = counters ? fields.RequiredCount("DiagnosticsLost") : 0,
            FaultsCaught = counters ? fields.RequiredCount("FaultsCaught") : 0,
            UnrecordedConnections = counters && fields.Has("UnrecordedConnections") ? fields.RequiredCount("UnrecordedConnections") : 0,
            Operation = operation,
            Action = action,
            NativeEventId = fields.RequiredNumber("NativeEventId"),
            Timestamp = fields.RequiredNumber("Timestamp"),
            SourceIp = fields.Text("SourceIp"),
            SourcePort = fields.Text("SourcePort"),
            User = fields.Text("User"),
            Dn = fields.Text("Dn"),
            Filter = fields.Text("Filter"),
            Scope = fields.Text("Scope"),
            Oid = fields.Text("Oid"),
            Attributes = fields.List("Attributes"),
            NewDn = fields.Text("NewDn"),
            RequestValueSize = fields.Number("RequestValueSize"),
            MatchedRuleName = fields.Text("MatchedRuleName"),
            Overrode = fields.Flag("Overrode"),
            RulesetHash = fields.Text("RulesetHash"),
            ExemptedRuleIndex = fields.Has("ExemptedRuleIndex") ? (int)fields.Number("ExemptedRuleIndex") : -1,
            ExemptedRuleName = fields.Text("ExemptedRuleName"),
            InputLimit = fields.Text("InputLimit"),
            ConfigSequence = IsApplyReport(operation) ? fields.RequiredNumber("ConfigSequence") : fields.Number("ConfigSequence"),
            DocumentHash = fields.Text("DocumentHash"),
            RuleCount = (int)fields.Number("RuleCount"),
            Reason = fields.Text("Reason"),
        };
    }

    private static bool IsApplyReport(string operation) => operation is "config_updated" or "config_rejected";
}
