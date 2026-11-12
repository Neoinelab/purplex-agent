using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Hosting;

/// <summary>
/// 규칙 파일 감시를 시작한다. 시작하지 못해도 경고만 남기고 계속한다(BR-26). 감시가 없어도 보호와 이벤트 수신은 살아 있어야 해서다.
/// RPC는 로그 앞머리(<c>RPC </c>)만 달리해 같은 코드를 쓴다.
/// </summary>
public sealed class RuleWatchStart
{
    private readonly IRuleWatcher _watcher;
    private readonly PathServices _services;
    private readonly string _prefix;

    public RuleWatchStart(IRuleWatcher watcher, PathServices services, string prefix = "")
    {
        _watcher = watcher;
        _services = services;
        _prefix = prefix;
    }

    public void Start()
    {
        try
        {
            _watcher.Start();
        }
        catch (IOException exception)
        {
            _services.Log.Warning($"{_prefix}규칙 파일 감시를 시작하지 못했습니다: {exception.Message}");
        }
    }
}
