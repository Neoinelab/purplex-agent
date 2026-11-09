using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Startup;

/// <summary>주기 처리 항목 하나. 이름은 오류 로그에 쓴다.</summary>
public sealed record PeriodicItem(string Name, Action Run);

/// <summary>
/// 100밀리초마다 항목을 차례로 부른다(BR-62). 한 항목의 예외가 다른 항목을 막지 않게 항목마다 잡아 로그를 남긴다.
/// 이 경계가 주기 처리의 워커 경계이므로 모든 예외를 잡는다.
/// </summary>
public sealed class PeriodicWork
{
    private readonly IReadOnlyList<PeriodicItem> _items;
    private readonly IAgentLog _log;

    public PeriodicWork(IReadOnlyList<PeriodicItem> items, IAgentLog log)
    {
        _items = items;
        _log = log;
    }

    public void RunOnce()
    {
        foreach (var item in _items)
        {
            try
            {
                item.Run();
            }
            catch (Exception exception)
            {
                _log.Error($"주기 처리 중 오류가 났습니다 ({item.Name}): {exception.GetType().Name}");
            }
        }
    }
}
