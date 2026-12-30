using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Startup;

/// <summary>시작 경로의 규칙 고르기 -> 첫 문서 쓰기 -> 기준 바이트 -> 주기 처리 흐름(BR-25, BR-26)을 실제 구성 요소와 Fake 바깥 일로 이어 본다.</summary>
public sealed class StartupBaselineFlowTests
{
    private readonly ManualTimeProvider _clock = new();
    private readonly StatusReasons _reasons = new(new ListAgentLog());
    private readonly RuleFileBaseline _baseline = new();
    private readonly FakeApplyEffects _effects = new();
    private readonly ScriptedStartupFiles _files;
    private readonly StartupRuleSelector _selector;
    private readonly ApplyTracker _tracker;
    private readonly RuleChangeProcessor _processor;

    public StartupBaselineFlowTests()
    {
        _files = new ScriptedStartupFiles("GOOD-A");
        var rules = new ScriptedRules();
        var pipeline = new RuleNormalizationPipeline(rules, rules, rules);
        var factory = new HookDocumentFactory(pipeline, rules, new HookDocumentOptions { Offsets = rules, ProgramDataDirectory = @"C:\pd" });
        var log = new ListAgentLog();
        _selector = new StartupRuleSelector(_files, factory, GroupSids.Over(rules, _reasons), _reasons);
        _tracker = new ApplyTracker(_effects, log, new ApplyTrackerOptions { Reasons = _reasons, Clock = _clock, Baseline = _baseline });
        var applier = new RuleApplier(factory, _tracker);
        var options = new RuleChangeOptions { Clock = _clock, Reasons = _reasons, Log = log, Baseline = _baseline };
        _processor = new RuleChangeProcessor(new FileReaderOver(_files), applier, options);
    }

    private StartupRuleSelection SelectAndWriteFirstDocument()
    {
        var selection = _selector.Select();
        var written = _tracker.Publish(selection.Document!, ApplyOrigin.Startup);
        _baseline.RecordStartup(selection, written.Succeeded);
        return selection;
    }

    private void SaveRulesFileAndPollAfterQuietPeriod(string content)
    {
        _files.ChangeRulesFile(content);
        _processor.NotifyChanged();
        _clock.Advance(TimeSpan.FromMilliseconds(500));
        _processor.Poll();
    }

    // Scenario: LDAP-002/S-25 .bak으로 시작한 뒤 규칙 파일을 .bak 내용으로 고치면 사유가 사라진다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-25")]
    public void Poll_RulesFileRestoredToBackupContent_WritesNewDocumentAndClearsInvalidReason()
    {
        _files.ChangeRulesFile("SYNTAX-broken");
        _files.SetBackup("GOOD-bak");
        var selection = SelectAndWriteFirstDocument();
        Assert.Equal(StartupRuleSource.Backup, selection.Source);
        Assert.Equal("LDAP rules file invalid: .bak 규칙으로 시작했습니다", _reasons.Get(StatusReasonSlot.RulesFileInvalid));
        var writesBefore = _effects.Writes.Count;

        SaveRulesFileAndPollAfterQuietPeriod("GOOD-bak");

        Assert.Equal(writesBefore + 1, _effects.Writes.Count);
        Assert.Null(_reasons.Get(StatusReasonSlot.RulesFileInvalid));
    }

    // Scenario: LDAP-002/S-26 규칙을 고른 뒤 파일이 바뀌어도 놓치지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-26")]
    public void Poll_FileChangedAfterSelectionBeforeFirstPoll_WritesDocumentFromChangedFile()
    {
        var selection = SelectAndWriteFirstDocument();
        Assert.Equal(StartupRuleSource.RulesFile, selection.Source);
        var writesBefore = _effects.Writes.Count;

        SaveRulesFileAndPollAfterQuietPeriod("GOOD-B");

        Assert.Equal(writesBefore + 1, _effects.Writes.Count);
        var latest = _effects.Writes[^1].Document;
        Assert.NotEqual(selection.Document!.DocumentHash, latest.DocumentHash);
    }

    private sealed class FileReaderOver : IRuleFileReader
    {
        private readonly ScriptedStartupFiles _files;

        public FileReaderOver(ScriptedStartupFiles files)
        {
            _files = files;
        }

        public RuleFileContent Read() => _files.ReadRulesFile() ?? throw new FileNotFoundException("규칙 파일 없음 흉내");
    }
}
