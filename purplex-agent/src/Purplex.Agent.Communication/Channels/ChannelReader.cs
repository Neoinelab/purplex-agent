using System.Security.Principal;

namespace Purplex.Agent.Communication.Channels;

/// <summary>객체를 읽기만 하는 주체와, 객체 종류마다 줄 정확한 권한 값(RPC-001 BR-4). 비교할 때도 비트까지 같아야 한다(BR-6).</summary>
public sealed record ChannelReader(SecurityIdentifier Principal, int MemoryAccess, int SignalAccess, int PipeAccess)
{
    public int AccessFor(ChannelObjectKind kind) => kind switch
    {
        ChannelObjectKind.Memory => MemoryAccess,
        ChannelObjectKind.Signal => SignalAccess,
        ChannelObjectKind.Pipe => PipeAccess,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "알 수 없는 통로 객체 종류입니다"),
    };
}
