using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Files;

public sealed class RuleApplyHistoryStoreTests : IDisposable
{
    private static readonly DateTimeOffset Applied = new(2026, 11, 5, 1, 2, 4, 123, TimeSpan.Zero);

    private readonly TempFolder _folder = new();
    private readonly ListAgentLog _log = new();

    public void Dispose() => _folder.Dispose();

    private static AppliedRecord RecordOf(ulong sequence, string rulesetHash = "11d2b3c4e5f60718") => new(
        sequence, "00c1a2b3d4e5f607", rulesetHash, 3, null, new DateTimeOffset(2026, 11, 5, 1, 2, 3, TimeSpan.Zero), Applied);

    private static string HistoryJson(int count) => JsonSerializer.Serialize(new
    {
        schemaVersion = 1,
        history = Enumerable.Range(1, count).Reverse().Select(number => new
        {
            sequence = number,
            documentHash = "00c1a2b3d4e5f607",
            rulesetHash = "11d2b3c4e5f60718",
            ruleCount = 3,
            version = (string?)null,
            updatedAt = "2026-11-05T01:02:03Z",
            appliedAt = "2026-11-05T01:02:04.123Z",
        }),
    });

    // Scenario: LDAP-001/S-57 적용 이력은 새 항목이 앞이고 100개까지 남는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-57")]
    public void Record_OnFullHistory_KeepsHundredEntriesNewestFirstWithDocumentedKeys()
    {
        var path = _folder.Write("rule-apply-history.json", HistoryJson(100));
        var store = new RuleApplyHistoryStore(path, _log);

        store.Record(RecordOf(101));

        using var document = JsonDocument.Parse(File.ReadAllText(path, Encoding.UTF8));
        var history = document.RootElement.GetProperty("history");
        Assert.Equal(100, history.GetArrayLength());
        Assert.Equal(101, history[0].GetProperty("sequence").GetInt32());
        Assert.Equal(
            ["sequence", "documentHash", "rulesetHash", "ruleCount", "version", "updatedAt", "appliedAt"],
            history[0].EnumerateObject().Select(property => property.Name));
        Assert.Equal(["rule-apply-history.json"], Directory.GetFiles(_folder.Root).Select(Path.GetFileName));
    }

    // Scenario: LDAP-001/S-58 이력 파일 문제로 처리가 멈추지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-58")]
    public void Record_BrokenJson_StartsNewHistoryWithOneEntryAndWarnsOnce()
    {
        var path = _folder.Write("rule-apply-history.json", "{ 깨진");
        var store = new RuleApplyHistoryStore(path, _log);

        store.Record(RecordOf(7));

        using var document = JsonDocument.Parse(File.ReadAllText(path, Encoding.UTF8));
        Assert.Equal(1, document.RootElement.GetProperty("history").GetArrayLength());
        Assert.Single(_log.Warnings);
    }

    // Scenario: LDAP-001/S-58 이력 파일 문제로 처리가 멈추지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-58")]
    public void Record_UnwritablePath_DoesNotThrowAndWarnsOnce()
    {
        var blocker = _folder.Write("blocker", "일반 파일");
        var store = new RuleApplyHistoryStore(Path.Combine(blocker, "rule-apply-history.json"), _log);

        var failure = Record.Exception(() => store.Record(RecordOf(7)));

        Assert.Null(failure);
        Assert.Single(_log.Warnings);
        Assert.Equal("일반 파일", File.ReadAllText(blocker));
    }

    // Scenario: LDAP-001/S-59 ruleUpdated는 규칙 묶음 해시로 판단한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-59")]
    [InlineData("h1", "h1", true)]
    [InlineData("h2", "h1", false)]
    [InlineData("h1", null, false)]
    public void IsAppliedByDll_ComparesCurrentRulesetHashWithNewestEntry(string current, string? applied, bool expected)
    {
        var path = _folder.PathOf("rule-apply-history.json");
        var store = new RuleApplyHistoryStore(path, _log);
        if (applied is not null)
        {
            store.Record(RecordOf(1, applied));
        }

        Assert.Equal(expected, store.IsAppliedByDll(current));
    }
}
