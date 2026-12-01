using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Events;

/// <summary>보내기 작업이 꺼내는 곳: 메모리 큐 하나와 채널별 WAL 둘(PIPE-001 BR-25).</summary>
public sealed record EventConsumerSources(EventMemoryQueue Queue, EventWal Ldap, EventWal Rpc);
