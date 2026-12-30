using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.SharedMemory;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>적용 추적기가 판단한 뒤의 바깥 일: 공유 메모리 쓰기, 규칙 파일 복원, 적용 이력과 마지막 적용 규칙 기록.</summary>
public sealed class ApplyEffects : IApplyEffects
{
    private readonly ISharedRuleWriter _writer;
    private readonly RulesetHashWatch _hashes;
    private readonly ApplyFileTargets _files;
    private readonly IAgentLog _log;
    private HookDocument? _written;

    public ApplyEffects(ISharedRuleWriter writer, RulesetHashWatch hashes, ApplyFileTargets files, IAgentLog log)
    {
        _writer = writer;
        _hashes = hashes;
        _files = files;
        _log = log;
    }

    /// <summary>
    /// 쓰기 전에 해시를 기억한다. DLL이 새 문서로 이벤트를 보내기 시작한 뒤에 기억하면 첫 이벤트가 "최근 문서와 다름"으로 경고되기 때문이다.
    /// 되돌림 문서도 같은 길을 지난다(BR-86).
    /// </summary>
    public SharedRuleWriteResult WriteDocument(HookDocument document)
    {
        _hashes.Remember(document.RulesetHash);
        _written = document;
        return _writer.Write(document.Bytes.Span);
    }

    public RestoreFileResult RestoreRulesFile() => _files.Rules.RestoreFromBackup();

    /// <summary>적용 이력을 남기고, 다음 시작에서 계정 조회가 실패해도 이 규칙으로 시작할 수 있게 규칙 자체도 남긴다.</summary>
    public void RecordApplied(AppliedRecord record)
    {
        _files.History.Record(record);
        if (_written is not { } document || document.DocumentHash != record.DocumentHash)
        {
            return;
        }

        var failure = RuleSetOf(document) is { } ruleSet ? _files.Rules.SaveLastApplied(ruleSet).ExceptionType : nameof(JsonException);
        if (failure is not null)
        {
            _log.Warning($"마지막 적용 규칙을 저장하지 못했습니다: {failure}");
        }
    }

    // 후킹 문서 안의 규칙은 계정 이름이 이미 SID라서, 꺼내 두면 계정을 다시 조회하지 않고 쓸 수 있다.
    private static byte[]? RuleSetOf(HookDocument document)
    {
        try
        {
            using var parsed = JsonDocument.Parse(document.Bytes);
            return parsed.RootElement.TryGetProperty("ruleSet", out var ruleSet) ? Encoding.UTF8.GetBytes(ruleSet.GetRawText()) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
