using System.Globalization;
using System.Text.Json;
using Purplex.Agent.Core.Enrichment;
using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Wal;

/// <summary>이벤트 하나를 WAL 문서(UTF-8 JSON 한 개)로 쓰고 읽는다(PIPE-001 4.2절, BR-16·BR-22). 채널은 item.Origin이다.</summary>
public static class WalDocument
{
    public const int Version = 1;

    internal const string FormatError = "문서 형식 오류";
    internal const string OtherChannel = "다른 채널의 문서";

    public static byte[] Write(NormalizedEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var json = new WalJsonBuilder();
        json.StartObject();
        json.Number("v", Version);
        json.Text("messageId", item.MessageId);
        json.Text("channel", ChannelName(item.Origin));
        json.Text("agentId", item.AgentId);
        json.Number("eventNumber", item.EventNumber);
        json.Text("verdict", item.Verdict);
        if (item.Origin == EventOrigin.Rpc && item.RpcSource is { } rpc)
        {
            WalEntryWriter.Write(json, rpc);
        }
        else
        {
            WalEntryWriter.Write(json, item.Source);
        }

        WriteStatus(json, item.Status);
        WriteDirectory(json, item.Directory);
        json.EndObject();
        return json.ToBytes();
    }

    public static WalDocumentRead Read(ReadOnlySpan<byte> document, EventOrigin channel)
    {
        try
        {
            using var parsed = JsonDocument.Parse(document.ToArray());
            return Read(parsed.RootElement, channel);
        }
        catch (Exception exception) when (exception is JsonException or FormatException or InvalidOperationException or KeyNotFoundException)
        {
            return new WalDocumentRead(null, FormatError);
        }
    }

    internal static string ChannelName(EventOrigin origin) => origin == EventOrigin.Rpc ? "rpc" : "ldap";

    private static WalDocumentRead Read(JsonElement root, EventOrigin channel)
    {
        var version = root.GetProperty("v").GetInt64();
        if (version != Version)
        {
            return new WalDocumentRead(null, "모르는 문서 버전 " + version.ToString(CultureInfo.InvariantCulture));
        }

        var messageId = WalEntryReader.RequiredText(root, "messageId");
        if (WalEntryReader.RequiredText(root, "channel") != ChannelName(channel))
        {
            return new WalDocumentRead(null, OtherChannel);
        }

        var entry = root.GetProperty("entry");
        var agentId = WalEntryReader.Text(root, "agentId", string.Empty);
        var number = WalEntryReader.Int(root, "eventNumber", 0);
        var verdict = WalEntryReader.Text(root, "verdict", string.Empty);
        var item = channel == EventOrigin.Rpc
            ? EventNormalizer.Normalize(WalEntryReader.Rpc(entry), agentId) with { EventNumber = number, Verdict = verdict }
            : new NormalizedEvent(WalEntryReader.Ldap(entry), agentId, number, verdict);
        return new WalDocumentRead(item with { MessageId = messageId, Status = ReadStatus(root), Directory = ReadDirectory(root) }, null);
    }

    private static void WriteStatus(WalJsonBuilder json, StatusAttachment? status)
    {
        if (status is null)
        {
            json.Null("status");
            return;
        }

        json.StartObject("status");
        json.Number("ruleCount", status.RuleCount);
        json.Number("uptimeSeconds", status.UptimeSeconds);
        json.Number("processedCount", status.ProcessedCount);
        json.Number("blockedCount", status.BlockedCount);
        json.EndObject();
    }

    private static void WriteDirectory(WalJsonBuilder json, DirectoryDetails? details)
    {
        if (details is null)
        {
            json.Null("ad");
            return;
        }

        json.StartObject("ad");
        json.Text("objectType", details.ObjectType);
        if (details.ChildCount is { } children)
        {
            json.Number("childCount", children);
        }
        else
        {
            json.Null("childCount");
        }

        json.EndObject();
    }

    private static StatusAttachment? ReadStatus(JsonElement root)
    {
        if (!root.TryGetProperty("status", out var status) || status.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return new StatusAttachment(
            WalEntryReader.Int(status, "ruleCount", 0),
            WalEntryReader.Long(status, "uptimeSeconds", 0),
            WalEntryReader.Long(status, "processedCount", 0),
            WalEntryReader.Long(status, "blockedCount", 0));
    }

    private static DirectoryDetails? ReadDirectory(JsonElement root)
    {
        if (!root.TryGetProperty("ad", out var details) || details.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        int? children = details.TryGetProperty("childCount", out var count) && count.ValueKind != JsonValueKind.Null ? count.GetInt32() : null;
        return new DirectoryDetails(WalEntryReader.RequiredText(details, "objectType"), children);
    }
}
