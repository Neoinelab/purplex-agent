using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>주입 전에 규칙 문서와 이벤트 통로가 준비되었는지 읽는다.</summary>
public interface IRpcInjectionReadiness
{
    bool IsReady { get; }
}

/// <summary>발견 경로가 공유하는 후보 입력이다. 입력만 받고 실제 조회는 작업 스레드가 맡는다.</summary>
public interface IProcessCandidateSink
{
    void Offer(ProcessEntry entry);
}

/// <summary>프로세스 생성 알림의 등록 결과와 수명을 제공한다.</summary>
public interface IProcessCreationSource
{
    Task<bool> StartAsync(IProcessCandidateSink sink, CancellationToken cancellationToken);

    Task StopAsync();
}
