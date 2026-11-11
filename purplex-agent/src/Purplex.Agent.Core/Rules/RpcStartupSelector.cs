using System.Text;
using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Rules;

/// <summary>
/// 시작 때 RPC 규칙을 고른다(RPC-001 BR-43~46). 규칙 파일이 깨졌어도 보호는 시작하되 이유를 상태 사유로 드러낸다.
/// 파일을 고치거나 다시 쓰지 않는다. RPC에는 함수 위치가 없으므로 LDAP의 함수 위치 갈래가 없다.
/// </summary>
public sealed class RpcStartupSelector
{
    public const string BackupReason = "RPC rules file invalid: .bak 규칙으로 시작했습니다";
    public const string EmptyReason = "RPC rules file invalid: 빈 규칙으로 시작했습니다";
    public const string EmptyDocumentFailure = "빈 규칙 문서를 만들지 못했습니다";

    private const string EmptyRules = "{\"apiVersion\":\"purplex/v1\",\"kind\":\"RpcRuleSet\",\"rules\":[]}";

    private readonly RpcDocumentFactory _factory;
    private readonly StatusReasons _reasons;
    private readonly StartupFileChooser<RpcDocument> _chooser;

    public RpcStartupSelector(IStartupRuleFiles files, RpcDocumentFactory factory, StatusReasons reasons)
    {
        _factory = factory;
        _reasons = reasons;
        _chooser = new StartupFileChooser<RpcDocument>(files, Attempt, new StartupReasonTexts(BackupReason, EmptyReason));
    }

    public RpcStartupSelection Select()
    {
        var empty = BuildEmpty();
        var chosen = _chooser.Choose(empty.Document);
        var selection = new RpcStartupSelection(chosen.Source, chosen.Reason)
        {
            Document = chosen.Document,
            Rejections = chosen.Rejections,
            FileBytes = chosen.FileBytes,
        };
        if (selection.Document is null)
        {
            // 원인이 파일이 아니라 라이브러리이므로 "파일 깨짐" 대신 적용 실패 자리에 둔다(BR-45).
            _reasons.Set(StatusReasonSlot.RpcRulesNotApplied, RpcReasonTexts.NotApplied(EmptyDocumentFailure));
            return selection with { Reason = null, EmptyDocumentError = string.Join("; ", empty.Errors) };
        }

        if (selection.Reason is not null)
        {
            _reasons.Set(StatusReasonSlot.RpcRulesFileInvalid, selection.Reason);
        }

        return selection;
    }

    private DocumentAttempt<RpcDocument> Attempt(RuleFileContent content)
    {
        var outcome = _factory.Create(content);
        return new DocumentAttempt<RpcDocument>(outcome.Document, outcome.Errors, false);
    }

    private RpcDocumentOutcome BuildEmpty() =>
        // 기본 시각을 Unix 0으로 고정해야 재시작해도 해시가 같다(BR-44).
        _factory.Create(new RuleFileContent(Encoding.UTF8.GetBytes(EmptyRules), DateTimeOffset.UnixEpoch));
}
