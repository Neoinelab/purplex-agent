using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Rules;

/// <summary>
/// 시작 때 규칙을 고른다(BR-58). 규칙 파일이 깨졌어도 보호는 시작하되 이유를 상태 사유로 드러낸다.
/// 파일을 고치거나 다시 쓰지 않는다(BR-61). 거부 오류는 결과에 담아 로그는 호출한 쪽이 남긴다(LDAP-002 BR-23).
/// </summary>
public sealed class StartupRuleSelector
{
    public const string BackupReason = "LDAP rules file invalid: .bak 규칙으로 시작했습니다";
    public const string EmptyReason = "LDAP rules file invalid: 빈 규칙으로 시작했습니다";
    public const string EmptyDocumentFailure = "빈 규칙 문서를 만들지 못했습니다";

    private const string EmptyRules = "{\"apiVersion\":\"purplex/v1\",\"kind\":\"LdapRuleSet\",\"rules\":[]}";

    private readonly HookDocumentFactory _factory;
    private readonly StatusReasons _reasons;
    private readonly StartupFileChooser<HookDocument> _chooser;

    public StartupRuleSelector(IStartupRuleFiles files, HookDocumentFactory factory, StatusReasons reasons)
    {
        _factory = factory;
        _reasons = reasons;
        _chooser = new StartupFileChooser<HookDocument>(files, TryBuild, new StartupReasonTexts(BackupReason, EmptyReason));
    }

    public StartupRuleSelection Select()
    {
        var empty = BuildEmpty();
        if (empty.OffsetsUnavailable)
        {
            // 함수 위치가 없으면 어떤 규칙도 문서로 만들 수 없다. 규칙 파일 탓이 아니므로 RulesFileInvalid는 켜지 않는다(BR-58).
            // 그래도 규칙 파일은 읽어 검증해 거부 오류를 남긴다(BR-24).
            var rejections = _chooser.RulesFileRejections();
            _reasons.Set(StatusReasonSlot.RulesNotApplied, ApplyReasonTexts.NotApplied(HookDocumentFactory.OffsetsFailure));
            return new StartupRuleSelection(StartupRuleSource.Empty, null) { Rejections = rejections, OffsetsUnavailable = true };
        }

        var chosen = _chooser.Choose(empty.Document);
        var selection = new StartupRuleSelection(chosen.Source, chosen.Reason)
        {
            Document = chosen.Document,
            Rejections = chosen.Rejections,
            FileBytes = chosen.FileBytes,
        };
        if (selection.Document is null)
        {
            // 원인이 파일이 아니라 라이브러리이므로 RulesFileInvalid 대신 적용 실패 자리에 둔다(BR-22).
            _reasons.Set(StatusReasonSlot.RulesNotApplied, ApplyReasonTexts.NotApplied(EmptyDocumentFailure));
            return selection with { Reason = null, EmptyDocumentError = string.Join("; ", empty.Errors) };
        }

        if (selection.Reason is not null)
        {
            _reasons.Set(StatusReasonSlot.RulesFileInvalid, selection.Reason);
        }

        return selection;
    }

    private static DocumentAttempt<HookDocument> ToAttempt(HookDocumentOutcome outcome) =>
        new(outcome.Document, outcome.Errors, outcome.OffsetsUnavailable);

    private DocumentAttempt<HookDocument> TryBuild(RuleFileContent content) => ToAttempt(_factory.Create(content));

    private HookDocumentOutcome BuildEmpty() =>
        // 기본 시각을 Unix 0으로 고정해야 재시작해도 규칙 묶음 해시가 같다(BR-59).
        _factory.Create(new RuleFileContent(Encoding.UTF8.GetBytes(EmptyRules), DateTimeOffset.UnixEpoch));
}
