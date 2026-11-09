namespace Purplex.Agent.Functional.Tests.Systems;

/// <summary>사용 사례 테스트가 외부 시스템을 쓰는 창구입니다. mock과 실제 연결이 같은 창구를 구현하고, 정리는 DisposeAsync가 합니다.</summary>
public interface IExternalSystem : IAsyncDisposable
{
    /// <summary>결과 표와 실패 메시지에 쓰는 시스템 이름입니다.</summary>
    string Name { get; }

    /// <summary>시스템을 쓸 수 있게 준비합니다.</summary>
    Task StartAsync(CancellationToken cancellationToken);
}
