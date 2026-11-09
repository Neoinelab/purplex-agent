using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Rules;

/// <summary>
/// 시작 때 규칙을 고른다(BR-58). 규칙 파일이 깨졌어도 보호는 시작하되 이유를 상태 사유로 드러낸다.
/// 파일을 고치거나 다시 쓰지 않는다(BR-61).
/// </summary>
public sealed class StartupRuleSelector
{
    public const string BackupReason = "LDAP rules file invalid: .bak 규칙으로 시작했습니다";
    public const string EmptyReason = "LDAP rules file invalid: 빈 규칙으로 시작했습니다";

    private const string EmptyRules = "{\"apiVersion\":\"purplex/v1\",\"kind\":\"LdapRuleSet\",\"rules\":[]}";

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
        if (empty.OffsetsUnavailable)
        {
            // 함수 위치가 없으면 어떤 규칙도 문서로 만들 수 없다. 규칙 파일 탓이 아니므로 RulesFileInvalid는 켜지 않는다(BR-58).
            _reasons.Set(StatusReasonSlot.RulesNotApplied, ApplyReasonTexts.NotApplied(HookDocumentFactory.OffsetsFailure));
            return new StartupRuleSelection(StartupRuleSource.Empty, null);
        }

        var selection = Choose(empty.Document);
        if (selection.Reason is not null)
        {
            _reasons.Set(StatusReasonSlot.RulesFileInvalid, selection.Reason);
        }

        return selection;
    }

    private StartupRuleSelection Choose(HookDocument? emptyDocument)
    {
        RuleFileContent? file;
        try
        {
            file = _files.ReadRulesFile();
        }
        catch (IOException)
        {
            return FallBackToBackup(emptyDocument);
        }

        if (file is null)
        {
            return Empty(null, emptyDocument);
        }

        var outcome = _factory.Create(file);
        return outcome.Document is null
            ? FallBackToBackup(emptyDocument)
            : new StartupRuleSelection(StartupRuleSource.RulesFile, null) { Document = outcome.Document };
    }

    private StartupRuleSelection FallBackToBackup(HookDocument? emptyDocument)
    {
        var backup = ReadBackupOrNull();
        var document = backup is null ? null : _factory.Create(backup).Document;
        return document is null
            ? Empty(EmptyReason, emptyDocument)
            : new StartupRuleSelection(StartupRuleSource.Backup, BackupReason) { Document = document };
    }

    private RuleFileContent? ReadBackupOrNull()
    {
        try
        {
            return _files.ReadBackup();
        }
        catch (IOException)
        {
            return null;
        }
    }

    private HookDocumentOutcome BuildEmpty() =>
        // 기본 시각을 Unix 0으로 고정해야 재시작해도 규칙 묶음 해시가 같다(BR-59).
        _factory.Create(new RuleFileContent(Encoding.UTF8.GetBytes(EmptyRules), DateTimeOffset.UnixEpoch));

    private static StartupRuleSelection Empty(string? reason, HookDocument? document) =>
        new(StartupRuleSource.Empty, reason) { Document = document };
}
