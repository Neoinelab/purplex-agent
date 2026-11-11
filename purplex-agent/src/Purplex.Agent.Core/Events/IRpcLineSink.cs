namespace Purplex.Agent.Core.Events;

/// <summary>파이프 연결 하나가 읽어 낸 줄을 받는 곳. 연결마다 따로 만들어진다.</summary>
public interface IRpcLineSink
{
    void Accept(ReadOnlySpan<byte> line);
}
