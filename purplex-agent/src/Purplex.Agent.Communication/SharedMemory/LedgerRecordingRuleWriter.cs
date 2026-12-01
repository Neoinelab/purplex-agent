using System.Text.Json;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Communication.SharedMemory;

/// <summary>규칙 문서를 마지막으로 쓴 곳을 적어 둘 칸: 어느 채널의 장부인지.</summary>
public sealed record LedgerSlot(PublishedRuleLedger Ledger, EventOrigin Channel);

/// <summary>
/// 공유 메모리 쓰기가 성공할 때마다 그 문서의 규칙 수·버전·시각을 장부에 적는다(HEALTH-001 BR-19). 쓰기 자체는 안쪽 쓰기에 맡기고 결과를 바꾸지 않는다.
/// 문서는 LDAP 후킹 설정(<c>ruleSet</c> 안에 규칙)과 RPC 규칙 문서(맨 위에 규칙) 두 모양이라 둘 다 읽는다.
/// </summary>
public sealed class LedgerRecordingRuleWriter : ISharedRuleWriter
{
    private readonly ISharedRuleWriter _inner;
    private readonly LedgerSlot _slot;
    private readonly TimeProvider _clock;

    public LedgerRecordingRuleWriter(ISharedRuleWriter inner, LedgerSlot slot, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(clock);
        _inner = inner;
        _slot = slot;
        _clock = clock;
    }

    public SharedRuleWriteResult Write(ReadOnlySpan<byte> document)
    {
        var result = _inner.Write(document);
        if (result.Succeeded)
        {
            _slot.Ledger.Record(_slot.Channel, Summarize(document, _clock.GetUtcNow()));
        }

        return result;
    }

    private static PublishedRuleSet Summarize(ReadOnlySpan<byte> document, DateTimeOffset writtenAt)
    {
        try
        {
            using var parsed = JsonDocument.Parse(document.ToArray());
            var root = parsed.RootElement;
            var set = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("ruleSet", out var inner) && inner.ValueKind == JsonValueKind.Object ? inner : root;
            return new PublishedRuleSet(CountRules(set), VersionOf(set), writtenAt);
        }
        catch (JsonException)
        {
            // 쓰기는 성공했으므로 시각만 남기고 내용은 모르는 것으로 둔다.
            return new PublishedRuleSet(0, string.Empty, writtenAt);
        }
    }

    private static int CountRules(JsonElement set) =>
        set.ValueKind == JsonValueKind.Object && set.TryGetProperty("rules", out var rules) && rules.ValueKind == JsonValueKind.Array ? rules.GetArrayLength() : 0;

    private static string VersionOf(JsonElement set) =>
        set.ValueKind == JsonValueKind.Object
        && set.TryGetProperty("metadata", out var metadata)
        && metadata.ValueKind == JsonValueKind.Object
        && metadata.TryGetProperty("version", out var version)
        && version.ValueKind == JsonValueKind.String
            ? version.GetString() ?? string.Empty
            : string.Empty;
}
