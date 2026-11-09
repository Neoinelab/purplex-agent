using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Hosting;

/// <summary>규칙 파일 감시를 시작한다. 시작하지 못해도 경고만 남기고 계속한다(BR-26). 감시가 없어도 보호와 이벤트 수신은 살아 있어야 해서다.</summary>
public sealed class RuleWatchStart
{
    private readonly IRuleWatcher _watcher;
    private readonly PathServices _services;

    public RuleWatchStart(IRuleWatcher watcher, PathServices services)
    {
        _watcher = watcher;
        _services = services;
    }

    public void Start()
    {
        try
        {
            _watcher.Start();
        }
        catch (IOException exception)
        {
            _services.Log.Warning($"규칙 파일 감시를 시작하지 못했습니다: {exception.Message}");
        }
    }
}
