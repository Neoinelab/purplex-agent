using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Core.Applying;

/// <summary>적용 추적기가 판단한 뒤 실제로 하는 바깥 일. 구현은 어댑터가 한다.</summary>
public interface IApplyEffects
{
    SharedRuleWriteResult WriteDocument(HookDocument document);

    /// <summary>.bak으로 규칙 파일을 되돌린다. .bak이 없으면 Restored가 false다.</summary>
    RestoreFileResult RestoreRulesFile();

    void RecordApplied(AppliedRecord record);
}
