using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Startup;

/// <summary>시작 때 사용자 계정을 SID로 바꾸지 못하면 마지막 적용 규칙으로 시작하고, 원래 규칙 파일을 계속 다시 시도한다(PRD FR-RULE-34d).</summary>
public sealed class StartupLastAppliedTests
{
    private const string LastAppliedReason = "LDAP rules file invalid: 계정을 조회하지 못해 마지막으로 적용한 규칙으로 시작했습니다";
    private const string BackupReason = "LDAP rules file invalid: .bak 규칙으로 시작했습니다";
    private const string EmptyReason = "LDAP rules file invalid: 빈 규칙으로 시작했습니다";
    private const string LookupDown = "시작 때 규칙 파일을 거부했습니다: " + ScriptedRules.UserFailure + " (계정 조회에 실패했습니다)";

    private readonly ManualTimeProvider _clock = new();
    private readonly StatusReasons _reasons = new(new ListAgentLog());
    private readonly ScriptedRules _rules = new() { UserLookup = SidLookupStatus.TransientFailure };
    private readonly UserSidUpdates _updates;

    public StartupLastAppliedTests()
    {
        _updates = new UserSidUpdates(_clock, TimeSpan.FromSeconds(600));
    }

    private StartupRuleSelection Select(ScriptedStartupFiles files)
    {
        var factory = new HookDocumentFactory(
            new RuleNormalizationPipeline(_rules, _rules, _rules),
            _rules,
            new HookDocumentOptions { Offsets = _rules, ProgramDataDirectory = @"C:\pd", UserSids = _updates });
        return new StartupRuleSelector(files, factory, GroupSids.Over(_rules, _reasons), _reasons).Select();
    }

    private static ScriptedStartupFiles Files(string file, string backup, string lastApplied)
    {
        var files = new ScriptedStartupFiles(file, backup);
        files.SetLastApplied(lastApplied);
        return files;
    }

    private static string TextOf(StartupRuleSelection selection) => Encoding.UTF8.GetString(selection.Document!.Bytes.Span);

    [Theory]
    [InlineData("GOOD-bak")]
    [InlineData("없음")]
    public void Select_UserLookupFails_StartsWithLastAppliedRulesInsteadOfBackupOrEmpty(string backup)
    {
        var selection = Select(Files("USER-file", backup, "GOOD-applied"));

        Assert.Contains("GOOD-applied", TextOf(selection), StringComparison.Ordinal);
        Assert.Equal(LastAppliedReason, _reasons.Get(StatusReasonSlot.RulesFileInvalid));
        Assert.Equal([LookupDown], selection.Rejections);
    }

    [Theory]
    [InlineData("GOOD-bak", "없음", null, BackupReason)]
    [InlineData("GOOD-bak", "SYNTAX-applied", "시작 때 마지막 적용 규칙을 쓰지 못했습니다: offset 0: 문법 오류", BackupReason)]
    [InlineData("없음", "읽기 실패", "시작 때 마지막 적용 규칙을 쓰지 못했습니다: 읽기 실패 흉내", EmptyReason)]
    public void Select_LastAppliedRulesUnusable_FallsBackAndLogsWhy(string backup, string lastApplied, string? logged, string reason)
    {
        var selection = Select(Files("USER-file", backup, lastApplied));

        Assert.Equal(reason, _reasons.Get(StatusReasonSlot.RulesFileInvalid));
        Assert.Equal(logged is null ? [LookupDown] : [LookupDown, logged], selection.Rejections);
    }

    [Theory]
    [InlineData("GOOD-bak", "GOOD-applied")]
    [InlineData("GOOD-bak", "없음")]
    [InlineData("USER-bak", "없음")]
    [InlineData("없음", "없음")]
    public void Select_UserLookupFails_KeepsRetryingTheRulesFileItself(string backup, string lastApplied)
    {
        Select(Files("USER-file", backup, lastApplied));

        _clock.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal("USER-file", Encoding.UTF8.GetString(_updates.Due()!.File.Bytes.Span));
    }

    [Fact]
    public void Select_RulesFileBrokenAndBackupLookupFails_StartsWithLastAppliedRules()
    {
        var selection = Select(Files("SYNTAX-file", "USER-bak", "GOOD-applied"));

        Assert.Contains("GOOD-applied", TextOf(selection), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SYNTAX-file", "GOOD-bak", "GOOD-bak")]
    [InlineData("GOOD-file", "GOOD-bak", "GOOD-file")]
    public void Select_NoUserLookupFailure_NeverUsesLastAppliedRules(string file, string backup, string used)
    {
        var selection = Select(Files(file, backup, "GOOD-applied"));

        Assert.Contains(used, TextOf(selection), StringComparison.Ordinal);
    }

    [Fact]
    public void RecordStartup_StartedWithLastAppliedRules_LeavesNoBaseline()
    {
        var selection = Select(Files("USER-file", "없음", "GOOD-applied"));
        var baseline = new RuleFileBaseline();

        baseline.RecordStartup(selection, written: true);

        Assert.False(baseline.Matches("USER-file"u8));
        Assert.False(baseline.Matches("GOOD-applied"u8));
    }

    [Theory]
    [InlineData(ApplyOrigin.PortalDeploy, null)]
    [InlineData(ApplyOrigin.OperatorEdit, null)]
    [InlineData(ApplyOrigin.Startup, LastAppliedReason)]
    [InlineData(ApplyOrigin.SidRefresh, LastAppliedReason)]
    [InlineData(ApplyOrigin.Rollback, LastAppliedReason)]
    public void Publish_DocumentFromTheRulesFile_EndsTheStartupReason(ApplyOrigin origin, string? reasonLeft)
    {
        var selection = Select(Files("USER-file", "없음", "GOOD-applied"));
        var tracker = new ApplyTracker(new FakeApplyEffects(), new ListAgentLog(), new ApplyTrackerOptions { Reasons = _reasons, Clock = _clock });

        tracker.Publish(selection.Document!, origin);

        Assert.Equal(reasonLeft, _reasons.Get(StatusReasonSlot.RulesFileInvalid));
    }
}
