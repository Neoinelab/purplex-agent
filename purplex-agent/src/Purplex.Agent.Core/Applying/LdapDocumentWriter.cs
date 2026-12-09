using System.Globalization;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Core.Applying;

/// <summary>
/// 후킹 설정 문서의 쓰기 한 번과 그 로그. 실패 로그는 사유와 별개로 출처에 관계없이 정확히 한 번 남긴다(LDAP-002 BR-67, BR-68).
/// </summary>
internal sealed class LdapDocumentWriter
{
    private readonly IApplyEffects _effects;
    private readonly IAgentLog _log;

    public LdapDocumentWriter(IApplyEffects effects, IAgentLog log)
    {
        _effects = effects;
        _log = log;
    }

    public static string FailureDetail(SharedRuleWriteResult failed) => failed.Error ?? "공유 메모리에 쓰지 못했습니다";

    public SharedRuleWriteResult Write(HookDocument document)
    {
        var written = _effects.WriteDocument(document);
        if (!written.Succeeded)
        {
            _log.Warning($"후킹 설정 문서를 공유 메모리에 쓰지 못했습니다: {FailureDetail(written)}");
        }
        else if (written.Warning is not null)
        {
            _log.Warning(written.Warning);
        }

        return written;
    }

    /// <summary>
    /// 같은 문서를 새 일련번호로 쓴다. DLL은 일련번호가 같으면 다시 읽지 않기 때문이다.
    /// 같은 문서가 앞선 일련번호로 이미 있으므로 실패해도 상태 사유는 켜지 않는다(PORTAL-004 BR-7).
    /// </summary>
    public void WriteAgain(LdapUpdate update, int number)
    {
        _log.Warning(
            $"LDAP DLL의 적용 보고가 없어 같은 규칙을 새 일련번호로 다시 씁니다 (일련번호 {Text(update.LastSequence)} → {Text(update.LastSequence + 1)}, {number}/{LdapUpdate.MaxRewrites})");
        var written = Write(update.Document);
        if (written.Succeeded)
        {
            update.Written(written.Sequence);
        }
    }

    private static string Text(ulong value) => value.ToString(CultureInfo.InvariantCulture);
}
