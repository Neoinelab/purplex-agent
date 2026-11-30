using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>규칙 파일 저장 결과. 실패하면 예외 형식 이름이 있다(M11).</summary>
public sealed record RuleSaved(bool Succeeded, string? ExceptionType);

/// <summary>
/// 배포한 규칙 파일의 저장과 되돌림(PORTAL-002 BR-6·BR-7·BR-9·BR-16). 받은 바이트를 그대로 저장하고 이전 파일은 .bak으로 남기며,
/// 저장한 바이트를 마지막 처리 바이트로 삼아 파일 감시가 다시 처리하지 않게 한다. 규칙 파일 쓰기는 모두 <see cref="IRuleFileSystem"/>을 거친다.
/// </summary>
public sealed class RuleDocumentSaver
{
    private readonly RuleFileStore _store;
    private readonly RuleFileBaseline _baseline;

    public RuleDocumentSaver(RuleFileStore store, RuleFileBaseline baseline)
    {
        _store = store;
        _baseline = baseline;
    }

    public RuleSaved Save(byte[] bytes, DateTimeOffset modified)
    {
        var saved = _store.Save(bytes);
        if (!saved.Succeeded)
        {
            return new RuleSaved(false, saved.ExceptionType);
        }

        TrySetModified(modified);
        _baseline.Update(bytes);
        return new RuleSaved(true, null);
    }

    /// <summary>.bak으로 규칙 파일을 되돌린다. 되돌렸으면 참이고, 되돌린 바이트가 마지막 처리 바이트가 된다.</summary>
    public bool Restore()
    {
        var restored = _store.RestoreFromBackup();
        if (restored.Restored)
        {
            _baseline.Update(restored.Bytes);
        }

        return restored.Restored;
    }

    /// <summary>지금 디스크 규칙 파일의 바이트. 파일이 없으면 null이다.</summary>
    public byte[]? DiskBytes()
    {
        try
        {
            return _store.ReadRulesFile()?.Bytes.ToArray();
        }
        catch (IOException)
        {
            return null;
        }
    }

    // 수정 시각을 못 맞춰도 파일 내용은 이미 저장됐다. 다시 시작한 뒤 정규화 시각만 파일 시각을 따른다.
    private void TrySetModified(DateTimeOffset modified)
    {
        try
        {
            _store.SetModified(modified);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 응답은 저장 성공으로 보낸다.
        }
    }
}
