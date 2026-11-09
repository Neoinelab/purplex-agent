using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>적용 추적기가 하는 바깥 일(메모리 쓰기, 파일 되돌림, 이력 기록)을 기록하는 대역.</summary>
public sealed class FakeApplyEffects : IApplyEffects
{
    private ulong _nextSequence;

    public FakeApplyEffects(ulong firstSequence = 1)
    {
        _nextSequence = firstSequence;
    }

    public List<(HookDocument Document, ulong Sequence)> Writes { get; } = [];

    public int RestoreCalls { get; private set; }

    public List<AppliedRecord> Recorded { get; } = [];

    /// <summary>null이면 .bak이 없는 것으로 본다.</summary>
    public byte[]? BackupBytes { get; set; } = "BACKUP"u8.ToArray();

    /// <summary>값이 있으면 공유 메모리 쓰기가 이 문구로 실패한다(일련번호는 쓰지 않는다).</summary>
    public string? WriteError { get; set; }

    /// <summary>값이 있으면 성공한 쓰기 결과에 이 경고를 실어 돌려준다.</summary>
    public string? WriteWarning { get; set; }

    public SharedRuleWriteResult WriteDocument(HookDocument document)
    {
        if (WriteError is not null)
        {
            return new SharedRuleWriteResult(false, 0, WriteError);
        }

        var sequence = _nextSequence++;
        Writes.Add((document, sequence));
        return new SharedRuleWriteResult(true, sequence, null) { Warning = WriteWarning };
    }

    public RestoreFileResult RestoreRulesFile()
    {
        RestoreCalls++;
        return BackupBytes is null ? new RestoreFileResult(false, default) : new RestoreFileResult(true, BackupBytes);
    }

    public void RecordApplied(AppliedRecord record) => Recorded.Add(record);
}
