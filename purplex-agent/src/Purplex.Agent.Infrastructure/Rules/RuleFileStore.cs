using System.Globalization;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>
/// 규칙 파일과 그 .bak을 읽고 저장하고 되돌린다(BR-51, 52, 70). 마지막 적용 규칙(.applied)도 여기에 둔다. 쓰기는 모두 임시 파일에 다 쓴 뒤 이름을 바꿔서,
/// 중간에 실패해도 원래 파일이 그대로 남는다.
/// </summary>
public sealed class RuleFileStore : IStartupRuleFiles, IRuleFileReader
{
    private readonly string _rulesPath;
    private readonly string _backupPath;
    private readonly string _lastAppliedPath;
    private readonly IRuleFileSystem _files;

    public RuleFileStore(string rulesPath, IRuleFileSystem files)
    {
        _rulesPath = rulesPath;
        _backupPath = rulesPath + ".bak";
        _lastAppliedPath = rulesPath + ".applied";
        _files = files;
    }

    public RuleFileContent? ReadRulesFile() => ReadOrNull(_rulesPath);

    public RuleFileContent? ReadBackup() => ReadOrNull(_backupPath);

    public RuleFileContent? ReadLastApplied() => ReadOrNull(_lastAppliedPath);

    public RuleFileContent Read() =>
        ReadOrNull(_rulesPath) ?? throw new FileNotFoundException("규칙 파일이 없습니다", _rulesPath);

    /// <summary>받은 바이트를 그대로 저장하고 이전 파일은 .bak으로 남긴다.</summary>
    public RuleFileSaveResult Save(ReadOnlySpan<byte> bytes)
    {
        var content = bytes.ToArray();
        try
        {
            if (_files.Exists(_rulesPath))
            {
                var modified = _files.GetLastWriteTime(_rulesPath);
                WriteAtomically(_backupPath, _files.ReadAllBytes(_rulesPath));
                TryCarryModified(_backupPath, modified);
            }

            WriteAtomically(_rulesPath, content);
            return new RuleFileSaveResult(true, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failed(exception);
        }
    }

    /// <summary>DLL이 적용을 확인한 규칙을 남긴다. 규칙 파일과 .bak은 건드리지 않는다.</summary>
    public RuleFileSaveResult SaveLastApplied(byte[] bytes)
    {
        try
        {
            WriteAtomically(_lastAppliedPath, bytes);
            return new RuleFileSaveResult(true, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failed(exception);
        }
    }

    /// <summary>저장한 규칙 파일의 수정 시각을 맞춘다. 다시 시작해 파일 시각으로 정규화해도 같은 해시가 나오게 한다(PORTAL-002 BR-9).</summary>
    public void SetModified(DateTimeOffset modified) => File.SetLastWriteTimeUtc(_rulesPath, modified.UtcDateTime);

    /// <summary>.bak 내용으로 규칙 파일을 되돌린다. .bak이 없거나 쓰지 못하면 파일은 그대로다.</summary>
    public RestoreFileResult RestoreFromBackup()
    {
        try
        {
            if (!_files.Exists(_backupPath))
            {
                return new RestoreFileResult(false, ReadOnlyMemory<byte>.Empty);
            }

            var bytes = _files.ReadAllBytes(_backupPath);
            WriteAtomically(_rulesPath, bytes);
            TryCarryModified(_rulesPath, _files.GetLastWriteTime(_backupPath));
            return new RestoreFileResult(true, bytes);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new RestoreFileResult(false, ReadOnlyMemory<byte>.Empty);
        }
    }

    private static RuleFileSaveResult Failed(Exception exception) =>
        new(false, exception.Message) { ExceptionType = exception.GetType().Name };

    private RuleFileContent? ReadOrNull(string path)
    {
        try
        {
            return _files.Exists(path)
                ? new RuleFileContent(_files.ReadAllBytes(path), _files.GetLastWriteTime(path))
                : null;
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new IOException(exception.Message, exception);
        }
    }

    // 되돌린 파일이 새로 고친 파일로 보이지 않게 수정 시각을 옮긴다. 못 옮겨도 내용은 맞으므로 저장은 성공이다.
    private static void TryCarryModified(string path, DateTimeOffset modified)
    {
        try
        {
            File.SetLastWriteTimeUtc(path, modified.UtcDateTime);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 조회에 늦은 시각이 보일 뿐이다.
        }
    }

    private void WriteAtomically(string target, byte[] bytes)
    {
        var temp = string.Create(CultureInfo.InvariantCulture, $"{target}.{Guid.NewGuid():N}.tmp");
        try
        {
            _files.WriteAllBytes(temp, bytes);
            _files.Replace(temp, target);
        }
        finally
        {
            if (_files.Exists(temp))
            {
                _files.Delete(temp);
            }
        }
    }
}
