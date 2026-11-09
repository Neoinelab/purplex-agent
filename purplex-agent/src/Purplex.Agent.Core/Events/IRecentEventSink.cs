namespace Purplex.Agent.Core.Events;

/// <summary>최근 이벤트 파일 쓰기 포트. 구현은 쓰기 실패로 이벤트 흐름을 막지 않아야 한다(BR-91).</summary>
public interface IRecentEventSink
{
    void Append(NormalizedEvent item);
}
