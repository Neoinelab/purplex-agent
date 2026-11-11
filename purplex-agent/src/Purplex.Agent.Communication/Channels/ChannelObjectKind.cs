namespace Purplex.Agent.Communication.Channels;

/// <summary>통로 객체의 종류. 읽기 주체에게 주는 권한 값이 종류마다 다르다(RPC-001 BR-4).</summary>
public enum ChannelObjectKind
{
    Memory,
    Signal,
    Pipe,
}
