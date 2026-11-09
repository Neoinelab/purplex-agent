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
    private const string RulesFileLabel = "규칙 파일";
    private const string BackupLabel = ".bak 파일";

    private readonly IStartupRuleFiles _files;
    private readonly HookDocumentFactory _factory;
    private readonly StatusReasons _reasons;

    public StartupRuleSelector(IStartupRuleFiles files, HookDocumentFactory factory, StatusReasons reasons)
    {
        _files = files;
        _factory = factory;
        _reasons = reasons;
    }

    public StartupRuleSelection Select()
    {
        var empty = BuildEmpty();
        var rejections = new List<string>();
        if (empty.OffsetsUnavailable)
        {
            // 함수 위치가 없으면 어떤 규칙도 문서로 만들 수 없다. 규칙 파일 탓이 아니므로 RulesFileInvalid는 켜지 않는다(BR-58).
            // 그래도 규칙 파일은 읽어 검증해 거부 오류를 남긴다(BR-24).
            TryDocument(_files.ReadRulesFile, RulesFileLabel, rejections);
            _reasons.Set(StatusReasonSlot.RulesNotApplied, ApplyReasonTexts.NotApplied(HookDocumentFactory.OffsetsFailure));
            return new StartupRuleSelection(StartupRuleSource.Empty, null) { Rejections = rejections, OffsetsUnavailable = true };
        }

        var selection = Choose(empty.Document, rejections);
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

    private StartupRuleSelection Choose(HookDocument? emptyDocument, List<string> rejections)
    {
        var file = TryDocument(_files.ReadRulesFile, RulesFileLabel, rejections);
        if (file.Document is not null)
        {
            return new StartupRuleSelection(StartupRuleSource.RulesFile, null)
            {
                Document = file.Document,
                Rejections = rejections,
                FileBytes = file.Content!.Bytes,
            };
        }

        if (!file.Failed)
        {
            return Empty(null, emptyDocument, rejections);
        }

        var backup = TryDocument(_files.ReadBackup, BackupLabel, rejections);
        return backup.Document is null
            ? Empty(EmptyReason, emptyDocument, rejections)
            : new StartupRuleSelection(StartupRuleSource.Backup, BackupReason) { Document = backup.Document, Rejections = rejections };
    }

    private Attempt TryDocument(Func<RuleFileContent?> read, string label, List<string> rejections)
    {
        RuleFileContent? content;
        try
        {
            content = read();
        }
        catch (IOException exception)
        {
            rejections.Add($"시작 때 {label}을 읽지 못했습니다: {exception.Message}");
            return new Attempt(null, null, true);
        }

        if (content is null)
        {
            return new Attempt(null, null, false);
        }

        var outcome = _factory.Create(content);
        if (outcome.Document is null && !outcome.OffsetsUnavailable)
        {
            rejections.AddRange(outcome.Errors.Select(error => $"시작 때 {label}을 거부했습니다: {error}"));
        }

        return new Attempt(content, outcome.Document, outcome.Document is null);
    }

    private HookDocumentOutcome BuildEmpty() =>
        // 기본 시각을 Unix 0으로 고정해야 재시작해도 규칙 묶음 해시가 같다(BR-59).
        _factory.Create(new RuleFileContent(Encoding.UTF8.GetBytes(EmptyRules), DateTimeOffset.UnixEpoch));

    private static StartupRuleSelection Empty(string? reason, HookDocument? document, List<string> rejections) =>
        new(StartupRuleSource.Empty, reason) { Document = document, Rejections = rejections };

    /// <summary>읽고 문서로 만들어 본 결과. <see cref="Failed"/>는 읽지 못했거나 거부된 경우다(파일이 없으면 false).</summary>
    private sealed record Attempt(RuleFileContent? Content, HookDocument? Document, bool Failed);
}
