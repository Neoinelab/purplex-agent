using System.Globalization;
using System.Text.Json;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>NDJSON 한 줄을 이벤트로 읽는다. 읽지 못한 줄은 내용을 로그에 남기지 않고(개인 정보) 바이트 길이만 남긴다.</summary>
public sealed class LdapEventLineReader
{
    private readonly IAgentLog _log;
    private long _failedCount;

    public LdapEventLineReader(IAgentLog log)
    {
        _log = log;
    }

    public long FailedCount => Interlocked.Read(ref _failedCount);

    public bool TryRead(ReadOnlySpan<byte> line, out LdapEventEntry? entry)
    {
        try
        {
            using var document = JsonDocument.Parse(line.ToArray());
            entry = Build(new EntryFields(document.RootElement));
            return true;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // 값에 잘못된 UTF-8이 있으면 GetString이 InvalidOperationException을 던진다.
            return Drop(line.Length, out entry);
        }
    }

    private static LdapEventEntry Build(EntryFields fields)
    {
        var operation = fields.RequiredText("Operation");
        var action = fields.RequiredText("Action");
        if (!EventOperations.IsKnown(operation) || action is not ("Allowed" or "Blocked"))
        {
            throw new JsonException("알 수 없는 Operation 또는 Action");
        }

        return new LdapEventEntry
        {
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
            MatchedRuleJson = fields.Text("MatchedRuleJson"),
            ExemptedRuleIndex = fields.Has("ExemptedRuleIndex") ? (int)fields.Number("ExemptedRuleIndex") : -1,
            ExemptedRuleName = fields.Text("ExemptedRuleName"),
            ConfigSequence = IsApplyReport(operation) ? fields.RequiredNumber("ConfigSequence") : fields.Number("ConfigSequence"),
            DocumentHash = fields.Text("DocumentHash"),
            RuleCount = (int)fields.Number("RuleCount"),
            Reason = fields.Text("Reason"),
        };
    }

    private static bool IsApplyReport(string operation) => operation is "config_updated" or "config_rejected";

    private bool Drop(int length, out LdapEventEntry? entry)
    {
        Interlocked.Increment(ref _failedCount);
        _log.Warning($"읽지 못한 이벤트 줄을 버렸습니다 ({length.ToString(CultureInfo.InvariantCulture)}바이트)");
        entry = null;
        return false;
    }
}
