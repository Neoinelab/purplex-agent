using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Injection.Processes;

/// <summary>알림 구독을 여는 OS 경계를 시험에서 바꿀 수 있게 한다.</summary>
public interface IProcessWatchPort
{
    IProcessWatchSubscription Open();
}

/// <summary>알림이 없으면 null을 반환하며 취소를 확인할 수 있는 짧은 단위로 기다린다.</summary>
public interface IProcessWatchSubscription : IDisposable
{
    ProcessEntry? Receive(CancellationToken cancellationToken);
}
