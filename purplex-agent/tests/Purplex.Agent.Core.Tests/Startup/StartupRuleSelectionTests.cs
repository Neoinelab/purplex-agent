using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Startup;

/// <summary>
/// 시작 때 규칙 고르기 보강(BR-22~25)의 계약:
/// <c>StartupRuleSelection.Rejections</c>(<c>IReadOnlyList&lt;string&gt;</c>, 경고 로그 문장 그대로),
/// <c>StartupRuleSelection.FileBytes</c>(<c>ReadOnlyMemory&lt;byte&gt;?</c>, 규칙 파일로 만든 문서의 파일 바이트),
/// <c>new StartupRejectionReporter(IAgentLog).Report(StartupRuleSelection)</c>,
/// <c>RuleFileBaseline.RecordStartup(StartupRuleSelection selection, bool written)</c>.
/// </summary>
public sealed class StartupRuleSelectionTests
{
    private const string LibraryFailure = "LDAP rules not applied by hook: 빈 규칙 문서를 만들지 못했습니다";
    private const string OffsetsFailure = "LDAP rules not applied by hook: 함수 위치를 구하지 못했습니다";
    private const string EmptyReason = "LDAP rules file invalid: 빈 규칙으로 시작했습니다";

    private readonly StatusReasons _reasons = new(new ListAgentLog());
    private readonly ListAgentLog _log = new();

    private StartupRuleSelector SelectorOver(IStartupRuleFiles files, IHookOffsetsSource? offsets = null, string? emptyFailure = null)
    {
        var rules = new ScriptedRules { EmptyDocumentFailure = emptyFailure };
        var pipeline = new RuleNormalizationPipeline(rules, rules, rules);
        var options = new HookDocumentOptions { Offsets = offsets ?? rules, ProgramDataDirectory = @"C:\pd" };
        return new StartupRuleSelector(files, new HookDocumentFactory(pipeline, rules, options), GroupSids.Over(rules, _reasons), _reasons);
    }

    // Scenario: LDAP-002/S-21 빈 규칙 문서를 만들지 못하면 실제와 다른 사유를 쓰지 않는다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-21")]
    [InlineData("GOOD-file", true, null)]
    [InlineData("없음", false, LibraryFailure)]
    [InlineData("SYNTAX-file", false, LibraryFailure)]
    public void Select_EmptyDocumentCannotBeBuilt_DoesNotClaimAnInvalidRulesFile(string rules, bool hasDocument, string? reason)
    {
        var selector = SelectorOver(new ScriptedStartupFiles(rules), emptyFailure: "라이브러리 오류");

        var selection = selector.Select();

        Assert.Equal(hasDocument, selection.Document is not null);
        Assert.Equal(reason, _reasons.Get(StatusReasonSlot.RulesNotApplied));
        Assert.Null(_reasons.Get(StatusReasonSlot.RulesFileInvalid));
    }

    // Scenario: LDAP-002/S-22 함수 위치가 첫 호출 뒤 실패로 바뀌어도 규칙 파일은 깨짐으로 분류하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-22")]
    public void Select_OffsetsFailAfterFirstCallButWrapped_UsesRulesFileWithoutReason()
    {
        var failsAfterFirst = new FailsAfterFirstCall();
        var selector = SelectorOver(new ScriptedStartupFiles("GOOD-file"), new OnceOffsetsSource(failsAfterFirst));

        var selection = selector.Select();

        Assert.Equal(StartupRuleSource.RulesFile, selection.Source);
        Assert.NotNull(selection.Document);
        Assert.Empty(_reasons.Current);
    }

    // Scenario: LDAP-002/S-23 시작 때 거부한 규칙 오류를 로그에 남긴다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-23")]
    [InlineData("SYNTAX-SECRETFILE", "없음", true, "시작 때 규칙 파일을 거부했습니다: offset 0: 문법 오류", EmptyReason)]
    [InlineData("읽기 실패", "없음", true, "시작 때 규칙 파일을 읽지 못했습니다: 읽기 실패 흉내", EmptyReason)]
    [InlineData("읽기 실패", "SYNTAX-SECRETBAK", true, "시작 때 .bak 파일을 거부했습니다: offset 0: 문법 오류", EmptyReason)]
    [InlineData("SYNTAX-SECRETFILE", "없음", false, "시작 때 규칙 파일을 거부했습니다: offset 0: 문법 오류", OffsetsFailure)]
    public void Report_RejectedAtStartup_LogsOneWarningWithoutFileContent(
        string file, string backup, bool offsetsAvailable, string expectedLog, string expectedReason)
    {
        var rules = new ScriptedRules { OffsetsAvailable = offsetsAvailable };
        var selection = SelectorOver(new ScriptedStartupFiles(file, backup), rules).Select();

        new StartupRejectionReporter(_log).Report(selection);

        Assert.Contains(expectedLog, _log.Warnings);
        Assert.DoesNotContain(_log.All, line => line.Contains("SECRET", StringComparison.Ordinal));
        Assert.Contains(expectedReason, _reasons.Current);
        Assert.Single(_reasons.Current);
    }

    // Scenario: LDAP-002/S-23 시작 때 거부한 규칙 오류를 로그에 남긴다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-23")]
    public void Report_RulesFileRejectedWithTwoErrors_LogsOneLinePerError()
    {
        var selection = SelectorOver(new ScriptedStartupFiles("INVALID-file", "GOOD-bak")).Select();

        new StartupRejectionReporter(_log).Report(selection);

        Assert.Equal(
            ["시작 때 규칙 파일을 거부했습니다: rules[0]: 오류 하나", "시작 때 규칙 파일을 거부했습니다: rules[1]: 오류 둘"],
            _log.Warnings);
    }

    // Scenario: LDAP-002/S-24 기준 바이트는 규칙 파일로 시작해 쓰기가 성공한 때만 정한다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-24")]
    [InlineData("GOOD-file", "GOOD-bak", true, true)]
    [InlineData("GOOD-file", "GOOD-bak", false, false)]
    [InlineData("SYNTAX-file", "GOOD-bak", true, false)]
    [InlineData("없음", "GOOD-bak", true, false)]
    public void RecordStartup_BaselineSetOnlyForRulesFileWrittenSuccessfully(string file, string backup, bool written, bool expectedMatch)
    {
        var files = new ScriptedStartupFiles(file, backup);
        var selection = SelectorOver(files).Select();
        var baseline = new RuleFileBaseline();

        baseline.RecordStartup(selection, written);

        Assert.Equal(expectedMatch, baseline.Matches(Encoding.UTF8.GetBytes(file)));
        Assert.False(baseline.Matches(Encoding.UTF8.GetBytes(backup)));
        Assert.Equal(1, files.RulesFileReads);
    }

    private sealed class FailsAfterFirstCall : IHookOffsetsSource
    {
        private int _calls;

        public HookOffsets? Find() => _calls++ == 0 ? ScriptedRules.Offsets() : null;
    }
}
