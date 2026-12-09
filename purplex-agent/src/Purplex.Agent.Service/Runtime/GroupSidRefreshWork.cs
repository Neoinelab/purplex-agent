using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Service.Runtime;

/// <summary>
/// 그룹 SID 다시 조회(<see cref="GroupSidRefresher"/>)를 주기 처리 밖의 작업 하나로 돌린다. 계정 조회는 AD가 느리면 오래 걸려
/// 100밀리초 주기 처리에서 직접 부르면 이벤트 처리와 시간 초과 확인이 멈추기 때문이다. 규칙 차례도 잡지 않는다(AGT-002 BR-12).
/// </summary>
public sealed class GroupSidRefreshWork
{
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(5);

    private readonly object _gate = new();
    private readonly GroupSidRefresher _refresher;
    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;
    private Task _running = Task.CompletedTask;
    private bool _stopped;

    public GroupSidRefreshWork(GroupSidRefresher refresher, TimeProvider clock, IAgentLog log)
    {
        _refresher = refresher;
        _clock = clock;
        _log = log;
    }

    /// <summary>앞의 작업이 끝났을 때만 새로 띄운다. 멈춘 뒤에는 띄우지 않는다(주기 처리는 멈출 때 한 번 더 돈다).</summary>
    public void StartIfIdle()
    {
        lock (_gate)
        {
            if (!_stopped && _running.IsCompleted)
            {
                _running = Task.Run(Run);
            }
        }
    }

    /// <summary>
    /// 호출 즉시 새 조회를 막고, 진행 중인 조회는 5초까지만 기다린다. OS 계정 조회는 취소할 수 없어 그보다 길면 두고 멈춘다.
    /// </summary>
    public async Task StopAsync()
    {
        Task running;
        lock (_gate)
        {
            _stopped = true;
            // 돌아온 뒤 끝나는 조회가 공유 메모리에 쓰지 못하게 표시한다(AGT-002 BR-22).
            _refresher.Stop();
            running = _running;
        }

        try
        {
            await running.WaitAsync(StopWait, _clock).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _log.Warning("그룹 SID 조회가 5초 안에 끝나지 않아 기다리지 않고 멈춥니다");
        }
    }

    private void Run()
    {
        try
        {
            _refresher.RunDue();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // 작업 경계다. 예외 메시지에는 계정 정보가 섞일 수 있어 형식 이름만 남긴다(AGT-002 5절).
            _log.Error($"그룹 SID 다시 조회 중 오류가 났습니다: {exception.GetType().Name}");
        }
    }
}
