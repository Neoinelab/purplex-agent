using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Events;

/// <summary>보내기 작업이 꺼내는 곳: 채널마다 자리를 나눈 메모리 큐와 채널별 WAL 둘(PIPE-001 BR-25).</summary>
public sealed record EventConsumerSources(EventMemoryQueue Queue, EventWal Ldap, EventWal Rpc);
