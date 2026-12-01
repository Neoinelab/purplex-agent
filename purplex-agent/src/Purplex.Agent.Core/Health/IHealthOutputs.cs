namespace Purplex.Agent.Core.Health;

/// <summary>상태 파일 쓰기(BR-28). 구현은 임시 파일에 다 쓴 뒤 이름을 바꿔 통째로 바꾸고, 쓰지 못하면 예외를 던진다.</summary>
public interface IAgentStatusFile
{
    string Path { get; }

    void Replace(Stream content);
}

/// <summary>지표 HTTP 수신(BR-45). 열지 못하면 <see cref="Start"/>가 예외를 던진다.</summary>
public interface IMetricsListener : IAsyncDisposable
{
    void Start(int port);
}
