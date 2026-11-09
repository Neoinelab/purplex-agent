using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Infrastructure.Rules;

/// <summary>
/// 규칙 파일 감시를 시작 경로에서 시작하고(BR-26), 알림을 변경 처리기로 넘긴다.
/// 규칙 폴더가 없으면 먼저 만든다. 감시 객체는 시작할 때 만들고, 모든 실패는 이유 글자를 그대로 담은 <see cref="IOException"/>으로 알린다.
/// </summary>
public sealed class RuleFileWatchStarter : IRuleWatcher, IDisposable
{
    private readonly string _path;
    private readonly RuleChangeProcessor _processor;
    private RuleFileWatcher? _watcher;

    public RuleFileWatchStarter(string path, RuleChangeProcessor processor)
    {
        _path = path;
        _processor = processor;
    }

    public void Start()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            _watcher = new RuleFileWatcher(_path);
            _watcher.Changed += (_, _) => _processor.NotifyChanged();
            _watcher.Start();
        }
        catch (Exception exception) when (exception is ArgumentException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            throw new IOException(exception.Message, exception);
        }
    }

    public void Dispose() => _watcher?.Dispose();
}
