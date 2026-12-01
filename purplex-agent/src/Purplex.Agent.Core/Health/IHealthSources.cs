using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Health;

/// <summary>포털 heartbeat와 같은 다섯 숫자의 원천(BR-16).</summary>
public interface IPortalCountReader
{
    PortalCounts Read();
}

/// <summary>포털 WebSocket이 열려 있고 handshake를 마쳤는지(BR-20).</summary>
public interface IPortalLinkState
{
    bool Connected { get; }
}

/// <summary>채널 하나의 큐 숫자. <see cref="SegmentBytes"/>가 null이면 폴더가 없는 것이다.</summary>
public sealed record ChannelQueueReading(long MemoryQueued, long WriteQueued, long WalPending, long WriteErrors, long? SegmentBytes);

/// <summary>채널별 큐 숫자 읽기(BR-23·BR-48). 그 채널의 보호가 꺼져 있으면 null이다.</summary>
public interface IHealthQueueReader
{
    ChannelQueueReading? Read(EventOrigin channel);
}

/// <summary>판정 한 번의 상태 정보를 만든다(3.5절).</summary>
public interface IAgentHealthComposer
{
    AgentHealth Compose(DateTimeOffset timestamp, IReadOnlyList<string> reasons);
}
