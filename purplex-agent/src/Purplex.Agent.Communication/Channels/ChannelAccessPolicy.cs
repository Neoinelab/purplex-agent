using System.Security.Principal;

namespace Purplex.Agent.Communication.Channels;

/// <summary>객체를 만들 때 전체 권한을 줄 주체와, 먼저 있던 객체를 믿을 수 있는 소유자(BR-14, BR-16). 읽기 주체는 RPC만 쓴다.</summary>
public sealed record ChannelAccessPolicy(IReadOnlyList<SecurityIdentifier> FullControl, IReadOnlyList<SecurityIdentifier> AllowedOwners)
{
    public IReadOnlyList<ChannelReader> Readers { get; init; } = [];
}
