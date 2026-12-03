using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.LogRetention;

/// <summary>
/// 같은 경고를 성공할 때까지 한 번만 남기려고 회차 사이에 기억한다(LOG-001 BR-26·BR-30·BR-35). 매시간 같은 줄이 쌓이지 않게 한다.
/// </summary>
internal sealed class RetentionWarnings
{
    private const string AnyCause = "";

    private readonly IAgentLog _log;
    private readonly Dictionary<string, string> _compress = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _remove = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _folders = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _usage = new(StringComparer.OrdinalIgnoreCase);

    public RetentionWarnings(IAgentLog log)
    {
        _log = log;
    }

    /// <summary>파일 이름이 같고 예외 형식도 같으면 다시 남기지 않는다. 형식이 바뀌면 새 원인이라 남긴다.</summary>
    public void CompressFailed(string path, string failureType)
    {
        if (Changed(_compress, path, failureType))
        {
            _log.Warning(RetentionLogText.CompressFailed(Path.GetFileName(path), failureType));
        }
    }

    public void RemoveFailed(string path, string failureType)
    {
        if (Changed(_remove, path, failureType))
        {
            _log.Warning(RetentionLogText.RemoveFailed(Path.GetFileName(path), failureType));
        }
    }

    public void CompressSucceeded(string path) => _compress.Remove(path);

    public void RemoveSucceeded(string path) => _remove.Remove(path);

    public void FolderUnreadable(string folder, string failureType)
    {
        if (Changed(_folders, folder, AnyCause))
        {
            _log.Warning(RetentionLogText.FolderUnreadable(folder, failureType));
        }
    }

    public void FolderRead(string folder) => _folders.Remove(folder);

    public void UsageUnknown(string drive, string reason)
    {
        if (Changed(_usage, drive, AnyCause))
        {
            _log.Warning(RetentionLogText.UsageUnknown(drive, reason));
        }
    }

    public void UsageKnown(string drive) => _usage.Remove(drive);

    /// <summary>목록을 읽은 폴더에서 사라진 파일의 기억을 지운다. 목록을 못 읽은 폴더의 기억은 둔다.</summary>
    public void Forget(IReadOnlyCollection<string> listedFolders, IReadOnlySet<string> presentPaths)
    {
        Prune(_compress, listedFolders, presentPaths);
        Prune(_remove, listedFolders, presentPaths);
    }

    private static bool Changed(Dictionary<string, string> memory, string key, string cause)
    {
        if (memory.TryGetValue(key, out var known) && known == cause)
        {
            return false;
        }

        memory[key] = cause;
        return true;
    }

    private static void Prune(Dictionary<string, string> memory, IReadOnlyCollection<string> listedFolders, IReadOnlySet<string> presentPaths)
    {
        var gone = memory.Keys
            .Where(path => !presentPaths.Contains(path) && listedFolders.Contains(Path.GetDirectoryName(path) ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            .ToList();
        foreach (var path in gone)
        {
            memory.Remove(path);
        }
    }
}
