using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>적용 추적기가 판단한 뒤의 바깥 일: 공유 메모리 쓰기, 규칙 파일 복원, 적용 이력 기록.</summary>
public sealed class ApplyEffects : IApplyEffects
{
    private readonly ISharedRuleWriter _writer;
    private readonly RulesetHashWatch _hashes;
    private readonly ApplyFileTargets _files;

    public ApplyEffects(ISharedRuleWriter writer, RulesetHashWatch hashes, ApplyFileTargets files)
    {
        _writer = writer;
        _hashes = hashes;
        _files = files;
    }

    /// <summary>
    /// 쓰기 전에 해시를 기억한다. DLL이 새 문서로 이벤트를 보내기 시작한 뒤에 기억하면 첫 이벤트가 "최근 문서와 다름"으로 경고되기 때문이다.
    /// 되돌림 문서도 같은 길을 지난다(BR-86).
    /// </summary>
    public SharedRuleWriteResult WriteDocument(HookDocument document)
    {
        _hashes.Remember(document.RulesetHash);
        return _writer.Write(document.Bytes.Span);
    }

    public RestoreFileResult RestoreRulesFile() => _files.Rules.RestoreFromBackup();

    public void RecordApplied(AppliedRecord record) => _files.History.Record(record);
}
