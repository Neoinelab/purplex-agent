using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Health;

/// <summary>판정의 로그 H5~H7(4.7절). H5·H6은 다시 성공할 때까지 한 번만, H7은 60초에 한 줄만 남긴다.</summary>
internal sealed class HealthCheckLog
{
    private static readonly TimeSpan ErrorInterval = TimeSpan.FromSeconds(60);

    private readonly IAgentLog _log;
    private readonly TimeProvider _clock;
    private readonly HashSet<string> _failing = [];
    private DateTimeOffset? _lastError;

    public HealthCheckLog(IAgentLog log, TimeProvider clock)
    {
        _log = log;
        _clock = clock;
    }

    public void CheckFailed(string item, string cause)
    {
        if (_failing.Add(item))
        {
            _log.Warning($"상태 검사를 하지 못했습니다 ({item}): {cause}");
        }
    }

    public void CheckSucceeded(string item) => _failing.Remove(item);

    public void FileFailed(string path, Exception exception)
    {
        if (_failing.Add(FileItem))
        {
            _log.Warning(HealthLogTexts.FileWriteFailed(path, exception));
        }
    }

    public void FileWritten() => _failing.Remove(FileItem);

    public void RoundFailed(Exception exception)
    {
        var now = _clock.GetUtcNow();
        if (_lastError is { } last && now - last < ErrorInterval)
        {
            return;
        }

        _lastError = now;
        _log.Error(HealthLogTexts.RoundFailed(exception));
    }

    // 검사 항목 이름(LSASS, 445)과 겹치지 않는 키다.
    private const string FileItem = "status-file";
}
