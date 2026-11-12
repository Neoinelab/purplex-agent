using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Infrastructure.PlatformFilters;

/// <summary>Windows 내장 RPC 필터 파일(<c>RpcPlatformFiltersPath</c>) 읽기. 없음은 FileNotFound·DirectoryNotFound로, 그 밖의 실패는 IO 예외로 알린다.</summary>
public sealed class PlatformFilterFileReader : IPlatformFilterFile
{
    private readonly string _path;

    public PlatformFilterFileReader(AgentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _path = settings.RpcPlatformFiltersPath;
    }

    public RuleFileContent Read()
    {
        try
        {
            return new RuleFileContent(File.ReadAllBytes(_path), new DateTimeOffset(File.GetLastWriteTimeUtc(_path), TimeSpan.Zero));
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new IOException(exception.Message, exception);
        }
    }
}

/// <summary>필터 파일 하나의 변경·생성·이름 변경·삭제를 알린다. 모으기는 받는 쪽이 한다(BR-24).</summary>
public sealed class PlatformFilterFileWatcher : IPlatformFilterWatcher, IDisposable
{
    private readonly string _path;
    private Rules.RuleFileWatcher? _watcher;

    public PlatformFilterFileWatcher(AgentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _path = settings.RpcPlatformFiltersPath;
    }

    public event EventHandler? Changed;

    public void Start()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            _watcher = new Rules.RuleFileWatcher(_path);
            _watcher.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
            _watcher.Start();
        }
        catch (Exception exception) when (exception is ArgumentException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            throw new IOException(exception.Message, exception);
        }
    }

    public void Dispose() => _watcher?.Dispose();
}
