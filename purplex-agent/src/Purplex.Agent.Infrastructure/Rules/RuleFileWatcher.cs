namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>
/// 규칙 파일 하나의 변경·생성·이름 변경·삭제 알림을 <see cref="Changed"/>로 알린다(BR-53).
/// 편집기는 저장 한 번에 알림을 여러 번 보내므로 모으는 일은 받는 쪽(RuleChangeProcessor)이 한다.
/// </summary>
public sealed class RuleFileWatcher : IDisposable
{
    private readonly FileSystemWatcher _watcher;

    public RuleFileWatcher(string path)
    {
        var fullPath = Path.GetFullPath(path);
        _watcher = new FileSystemWatcher(Path.GetDirectoryName(fullPath)!, Path.GetFileName(fullPath))
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
        };
        _watcher.Changed += Raise;
        _watcher.Created += Raise;
        _watcher.Deleted += Raise;
        _watcher.Renamed += Raise;
    }

    public event EventHandler? Changed;

    public void Start() => _watcher.EnableRaisingEvents = true;

    public void Dispose() => _watcher.Dispose();

    private void Raise(object sender, FileSystemEventArgs e) => Changed?.Invoke(this, EventArgs.Empty);
}
