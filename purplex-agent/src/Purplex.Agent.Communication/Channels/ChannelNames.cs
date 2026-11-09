namespace Purplex.Agent.Communication.Channels;

/// <summary>통로 객체 이름. 파이프는 <c>\\.\pipe\...</c> 전체 이름이다.</summary>
public sealed record ChannelNames(string MemoryName, string ChangeSignalName, string PipeName);
