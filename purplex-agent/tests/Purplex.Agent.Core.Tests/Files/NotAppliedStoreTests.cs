using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Files;

/// <summary>
/// 적용 이력 파일의 최상위 키 <c>notApplied</c>(PORTAL-004 BR-29~BR-33, 4.3절).
/// 계약(Infrastructure.Rules): <c>RuleApplyHistoryStore</c>가 <c>INotAppliedStore</c>를 구현한다.
/// </summary>
public sealed class NotAppliedStoreTests : IDisposable
{
    private const string FileName = "rule-apply-history.json";
    private const string RulesetHash = "11d2b3c4e5f60718";
    private const string UnreadablePrefix = "적용 이력 파일의 미적용 기록을 읽지 못해 무시합니다: ";

    private readonly TempFolder _folder = new();
    private readonly ListAgentLog _log = new();

    public void Dispose() => _folder.Dispose();

    private static NotAppliedRecord Sample => new()
    {
        Reason = "no_response",
        ProcessId = 712,
        Attempts = 4,
        Detail = "LDAP DLL이 같은 규칙을 4번 써도 응답하지 않았습니다 (일련번호 8~11, 해시 00c1a2b3d4e5f607)",
        OccurredAt = new DateTimeOffset(2026, 12, 8, 9, 0, 40, TimeSpan.Zero),
        Sequence = 11,
        DocumentHash = "00c1a2b3d4e5f607",
    };

    private static AppliedRecord Applied(ulong sequence) => new(
        sequence, "00c1a2b3d4e5f607", RulesetHash, 3, null, null, new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));

    private string HistoryPath => _folder.PathOf(FileName);

    private RuleApplyHistoryStore Store() => new(HistoryPath, _log);

    // Scenario: PORTAL-004/S-24 기록과 이력은 서로를 지우지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-24")]
    public void SaveThenRecord_ExistingHistory_KeepsBothWithSpecKeys()
    {
        var store = Store();
        store.Record(Applied(1));
        store.Record(Applied(2));

        store.Save(Sample);
        store.Record(Applied(3));

        using var document = JsonDocument.Parse(File.ReadAllBytes(HistoryPath));
        var root = document.RootElement;
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal([3, 2, 1], root.GetProperty("history").EnumerateArray().Select(entry => entry.GetProperty("sequence").GetInt32()));
        var saved = root.GetProperty("notApplied");
        Assert.Equal(
            ["reason", "processId", "attempts", "detail", "occurredAt", "sequence", "documentHash"],
            saved.EnumerateObject().Select(property => property.Name));
        Assert.Equal("2026-12-08T09:00:40Z", saved.GetProperty("occurredAt").GetString());
        Assert.Equal((712, 4, 11), (saved.GetProperty("processId").GetInt32(), saved.GetProperty("attempts").GetInt32(), saved.GetProperty("sequence").GetInt32()));
        Assert.Equal(Sample, Store().Load());
    }

    // Scenario: PORTAL-004/S-24 기록과 이력은 서로를 지우지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-24")]
    public void Clear_StoredRecord_RemovesTheKeyAndKeepsHistory()
    {
        var store = Store();
        store.Record(Applied(1));
        store.Save(Sample with { ProcessId = null });
        var reloaded = Store().Load();

        store.Clear();

        Assert.Null(reloaded!.ProcessId);
        using var document = JsonDocument.Parse(File.ReadAllBytes(HistoryPath));
        Assert.False(document.RootElement.TryGetProperty("notApplied", out _));
        Assert.Equal(1, document.RootElement.GetProperty("history").GetArrayLength());
    }

    // Scenario: PORTAL-004/S-27 기록이 깨졌으면 무시하고 이력은 그대로 읽는다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-27")]
    [InlineData("", null)]
    [InlineData(",\"notApplied\":null", null)]
    [InlineData(",\"notApplied\":\"x\"", "notApplied 형식이 다름")]
    [InlineData(
        ",\"notApplied\":{\"processId\":712,\"attempts\":4,\"detail\":\"d\",\"occurredAt\":\"2026-12-08T09:00:40Z\",\"sequence\":11,\"documentHash\":\"h\"}",
        "reason 없음")]
    public void Load_BrokenRecord_IgnoresItAndStillReadsHistory(string value, string? cause)
    {
        _folder.Write(FileName, $$"""{"schemaVersion":1,"history":[{"sequence":1,"rulesetHash":"{{RulesetHash}}"}]{{value}}}""");
        var store = Store();

        var record = store.Load();
        var applied = store.IsAppliedByDll(RulesetHash);

        Assert.Null(record);
        Assert.True(applied);
        Assert.Equal(cause is null ? [] : [UnreadablePrefix + cause], _log.Warnings);
    }

    // Scenario: PORTAL-004/S-41 로그 문구가 4.5절과 같다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-41")]
    public void Save_WriteFails_WarnsWithExceptionTypeOnly()
    {
        // 파일 이름에 쓸 수 없는 글자를 넣으면 IOException이 나고, 그 메시지에는 경로("비밀 경로")가 들어간다.
        var folder = _folder.CreateDirectory("비밀 경로");
        var store = new RuleApplyHistoryStore(System.IO.Path.Combine(folder, "history|.json"), _log);

        var failure = Record.Exception(() => store.Save(Sample));

        Assert.Null(failure);
        Assert.Equal(["미적용 기록을 적용 이력 파일에 쓰지 못했습니다: IOException"], _log.Warnings);
        Assert.DoesNotContain(_log.All, line => line.Contains("비밀 경로", StringComparison.Ordinal));
        Assert.DoesNotContain(_log.All, line => line.Contains("4번 써도", StringComparison.Ordinal));
    }
}
