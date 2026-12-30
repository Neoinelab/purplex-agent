using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Rules;

/// <summary>
/// 시작 때 규칙을 고른다(BR-58). 규칙 파일이 깨졌어도 보호는 시작하되 이유를 상태 사유로 드러낸다.
/// 계정 이름을 SID로 바꾸지 못한 것은 파일이 깨진 것이 아니므로, .bak이나 빈 규칙보다 마지막 적용 규칙을 먼저 쓴다.
/// 파일을 고치거나 다시 쓰지 않는다(BR-61). 거부 오류는 결과에 담아 로그는 호출한 쪽이 남긴다(LDAP-002 BR-23).
/// </summary>
public sealed class StartupRuleSelector
{
    public const string BackupReason = "LDAP rules file invalid: .bak 규칙으로 시작했습니다";
    public const string EmptyReason = "LDAP rules file invalid: 빈 규칙으로 시작했습니다";
    public const string LastAppliedReason = "LDAP rules file invalid: 계정을 조회하지 못해 마지막으로 적용한 규칙으로 시작했습니다";
    public const string EmptyDocumentFailure = "빈 규칙 문서를 만들지 못했습니다";

    private const string EmptyRules = "{\"apiVersion\":\"purplex/v1\",\"kind\":\"LdapRuleSet\",\"rules\":[]}";

    private readonly IStartupRuleFiles _files;
    private readonly HookDocumentFactory _factory;
    private readonly GroupSidMemory _sids;
    private readonly StatusReasons _reasons;
    private readonly StartupFileChooser<HookDocument> _chooser;
    private bool _userSidFailed;
    private HookDocument? _lastApplied;
    private IReadOnlyList<string> _lastAppliedErrors = [];

    public StartupRuleSelector(IStartupRuleFiles files, HookDocumentFactory factory, GroupSidMemory sids, StatusReasons reasons)
    {
        _files = files;
        _factory = factory;
        _sids = sids;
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

        _userSidFailed = false;
        _lastApplied = null;
        _lastAppliedErrors = [];
        var chosen = _chooser.Choose(empty.Document);
        if (_lastApplied is { } lastApplied)
        {
            // 규칙 파일로 만든 문서가 아니라서 기준 바이트를 두지 않는 .bak과 같게 다룬다(BR-25).
            chosen = chosen with { Source = StartupRuleSource.Backup, Reason = LastAppliedReason, Document = lastApplied };
        }

        var selection = new StartupRuleSelection(chosen.Source, chosen.Reason)
        {
            Document = chosen.Document,
            Rejections = [.. chosen.Rejections, .. _lastAppliedErrors.Select(error => $"시작 때 마지막 적용 규칙을 쓰지 못했습니다: {error}")],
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

    private DocumentAttempt<HookDocument> TryBuild(RuleFileContent content)
    {
        if (_lastApplied is not null)
        {
            // 마지막 적용 규칙을 쓰기로 했으므로 .bak은 만들어 보지 않는다.
            return new DocumentAttempt<HookDocument>(null, [], Quiet: true);
        }

        // Create는 규칙 파일의 재시도 예약을 지운다. 그 예약을 남겨야 하는 .bak은 예약과 상관없는 CreateWith로 만든다.
        var outcome = _userSidFailed ? _factory.CreateWith(content, _sids) : _factory.Create(content);
        if (outcome.UserSidFailure)
        {
            _userSidFailed = true;
            _lastApplied = BuildLastApplied();
        }

        return ToAttempt(outcome);
    }

    // 없거나 못 쓰면 null이고, 그때는 .bak과 빈 규칙 순서로 간다.
    private HookDocument? BuildLastApplied()
    {
        try
        {
            if (_files.ReadLastApplied() is not { } content)
            {
                return null;
            }

            var outcome = _factory.CreateWith(content, _sids);
            _lastAppliedErrors = outcome.Errors;
            return outcome.Document;
        }
        catch (IOException exception)
        {
            _lastAppliedErrors = [exception.Message];
            return null;
        }
    }

    private HookDocumentOutcome BuildEmpty() =>
        // 기본 시각을 Unix 0으로 고정해야 재시작해도 규칙 묶음 해시가 같다(BR-59).
        _factory.Create(new RuleFileContent(Encoding.UTF8.GetBytes(EmptyRules), DateTimeOffset.UnixEpoch));
}
