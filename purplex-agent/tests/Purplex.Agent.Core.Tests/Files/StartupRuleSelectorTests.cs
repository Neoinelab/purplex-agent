using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Files;

public sealed class StartupRuleSelectorTests : IDisposable
{
    private const string BackupReason = "LDAP rules file invalid: .bak 규칙으로 시작했습니다";
    private const string EmptyReason = "LDAP rules file invalid: 빈 규칙으로 시작했습니다";

    private readonly TempFolder _folder = new();
    private readonly StatusReasons _reasons = new(new ListAgentLog());

    public void Dispose() => _folder.Dispose();

    /// <summary>파일 상태 글자를 그대로 돌려주는 대역. "없음"은 null, "읽기 실패"는 IOException이다.</summary>
    private sealed class ScriptedFiles : IStartupRuleFiles
    {
        private readonly string _file;
        private readonly string _backup;

        public ScriptedFiles(string file, string backup)
        {
            _file = file;
            _backup = backup;
        }

        public RuleFileContent? ReadRulesFile() => Content(_file);

        public RuleFileContent? ReadBackup() => Content(_backup);

        public RuleFileContent? ReadLastApplied() => null;

        private static RuleFileContent? Content(string state) => state switch
        {
            "없음" => null,
            "읽기 실패" => throw new IOException("읽기 실패 흉내"),
            _ => new RuleFileContent(Encoding.UTF8.GetBytes(state), new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero)),
        };
    }

    private StartupRuleSelector SelectorOver(IStartupRuleFiles files, bool offsetsAvailable = true)
    {
        var rules = new ScriptedRules { OffsetsAvailable = offsetsAvailable };
        var pipeline = new RuleNormalizationPipeline(rules, rules, rules);
        var options = new HookDocumentOptions { Offsets = rules, ProgramDataDirectory = @"C:\pd" };
        return new StartupRuleSelector(files, new HookDocumentFactory(pipeline, rules, options), GroupSids.Over(rules, _reasons), _reasons);
    }

    // Scenario: LDAP-001/S-38 시작 때 규칙을 고른다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-38")]
    [InlineData("GOOD-file", "없음", StartupRuleSource.RulesFile, null)]
    [InlineData("GOOD-file", "SYNTAX-bak", StartupRuleSource.RulesFile, null)]
    [InlineData("없음", "GOOD-bak", StartupRuleSource.Empty, null)]
    [InlineData("없음", "없음", StartupRuleSource.Empty, null)]
    [InlineData("SYNTAX-file", "GOOD-bak", StartupRuleSource.Backup, BackupReason)]
    [InlineData("INVALID-file", "GOOD-bak", StartupRuleSource.Backup, BackupReason)]
    [InlineData("읽기 실패", "GOOD-bak", StartupRuleSource.Backup, BackupReason)]
    [InlineData("BIG-file", "GOOD-bak", StartupRuleSource.Backup, BackupReason)]
    [InlineData("SYNTAX-file", "SYNTAX-bak", StartupRuleSource.Empty, EmptyReason)]
    [InlineData("SYNTAX-file", "없음", StartupRuleSource.Empty, EmptyReason)]
    public void Select_ByFileAndBackupState_PicksRulesAndReason(string file, string backup, StartupRuleSource source, string? reason)
    {
        var selector = SelectorOver(new ScriptedFiles(file, backup));

        var selection = selector.Select();

        Assert.Equal(source, selection.Source);
        Assert.Equal(reason, _reasons.Get(StatusReasonSlot.RulesFileInvalid));
        Assert.Equal(reason, selection.Reason);
    }

    // Scenario: LDAP-001/S-38 시작 때 규칙을 고른다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-38")]
    [InlineData("GOOD-file", "GOOD-bak")]
    [InlineData("SYNTAX-file", "SYNTAX-bak")]
    [InlineData("없음", "없음")]
    public void Select_OffsetsUnavailable_BuildsNoDocumentAndReportsNotAppliedReasonOnly(string file, string backup)
    {
        var selector = SelectorOver(new ScriptedFiles(file, backup), offsetsAvailable: false);

        var selection = selector.Select();

        Assert.Null(selection.Document);
        Assert.Equal("LDAP rules not applied by hook: 함수 위치를 구하지 못했습니다", _reasons.Get(StatusReasonSlot.RulesNotApplied));
        Assert.Null(_reasons.Get(StatusReasonSlot.RulesFileInvalid));
    }

    // Scenario: LDAP-001/S-39 빈 규칙은 재시작해도 해시가 같고 파일을 만들지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-39")]
    public void Select_NoRulesFileTwice_GivesSameRulesetHashAndCreatesNoFile()
    {
        var store = new RuleFileStore(_folder.PathOf("ldap-rules.json"), new PhysicalRuleFileSystem());
        var selector = SelectorOver(store);

        var first = selector.Select();
        var second = selector.Select();

        Assert.Equal(StartupRuleSource.Empty, first.Source);
        Assert.Equal(first.Document!.RulesetHash, second.Document!.RulesetHash);
        Assert.Empty(Directory.GetFileSystemEntries(_folder.Root));
    }

    // Scenario: LDAP-001/S-40 시작 때의 적용은 파일을 다시 쓰지 않는다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-40")]
    [InlineData("rules")]
    [InlineData("backup")]
    public void Select_UsingFileWithoutUpdatedAt_LeavesFilesUntouchedAndUsesItsModifiedTime(string source)
    {
        var path = _folder.PathOf("ldap-rules.json");
        var modified = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        var rulesText = source == "rules" ? "GOOD-main" : "SYNTAX-main";
        File.WriteAllText(path, rulesText);
        File.SetLastWriteTimeUtc(path, modified);
        File.WriteAllText(path + ".bak", "GOOD-bak");
        File.SetLastWriteTimeUtc(path + ".bak", modified.AddDays(-1));
        var before = Snapshot(path);
        var selector = SelectorOver(new RuleFileStore(path, new PhysicalRuleFileSystem()));

        var selection = selector.Select();

        Assert.Equal(before, Snapshot(path));
        var expectedSeconds = new DateTimeOffset(source == "rules" ? modified : modified.AddDays(-1)).ToUnixTimeSeconds();
        Assert.Contains($"@{expectedSeconds}", Encoding.UTF8.GetString(selection.Document!.Bytes.Span), StringComparison.Ordinal);
    }

    // 튜플 안의 byte[]는 참조로 비교되므로 내용을 16진수 글자로 바꿔 비교한다.
    private static (string Main, DateTime MainTime, string Backup, DateTime BackupTime) Snapshot(string path) =>
        (Convert.ToHexString(File.ReadAllBytes(path)), File.GetLastWriteTimeUtc(path), Convert.ToHexString(File.ReadAllBytes(path + ".bak")), File.GetLastWriteTimeUtc(path + ".bak"));
}
