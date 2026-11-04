namespace Purplex.Agent.Service.Hosting;

/// <summary>시작 로그를 쓴 뒤에 완료되는 신호. 테스트와 호출자가 "시작됨"을 기다리는 데 쓴다.</summary>
public sealed class HostStartSignal
{
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task Started => _started.Task;

    public void MarkStarted() => _started.TrySetResult();
}
