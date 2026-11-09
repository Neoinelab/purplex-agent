namespace Purplex.Agent.Communication.Channels;

/// <summary>통로 프로필. 운영과 시험이 같은 코드를 다른 프로필로 쓴다(BR-14).</summary>
public sealed record ChannelProfile(ChannelNames Names, ChannelAccessPolicy Access);
