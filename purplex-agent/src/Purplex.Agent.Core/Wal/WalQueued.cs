using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Wal;

/// <summary>쓰기 대기열에 든 이벤트 하나. FromMemoryQueue는 멈출 때 메모리 큐에서 옮긴 것이다(BR-45의 두 갈래).</summary>
internal readonly record struct WalQueued(NormalizedEvent Item, DateTimeOffset At, bool FromMemoryQueue);
