namespace Purplex.Agent.Core.Events;

/// <summary>
/// 보낼 곳이 생기기를 여러 출처에서 함께 기다린다. 아직 끝나지 않은 기다림은 다음 번에 그대로 다시 쓴다.
/// 매번 새로 기다리면, 오래 비어 있는 출처(평소의 WAL)에 끝나지 않는 기다림이 쌓여 메모리가 계속 늘기 때문이다.
/// 한 작업에서만 부른다. 처음 받은 취소 토큰을 끝까지 쓴다.
/// </summary>
public sealed class WorkWaits
{
    private readonly IReadOnlyList<Func<CancellationToken, Task>> _sources;
    private readonly Task?[] _pending;
    private readonly CancellationToken _cancellationToken;

    public WorkWaits(IReadOnlyList<Func<CancellationToken, Task>> sources, CancellationToken cancellationToken)
    {
        _sources = sources;
        _pending = new Task?[sources.Count];
        _cancellationToken = cancellationToken;
    }

    /// <summary>출처 하나라도 깨어나면 true, 멈춤 요청이면 false다.</summary>
    public async Task<bool> WaitAnyAsync()
    {
        var waits = new Task[_pending.Length];
        for (var index = 0; index < waits.Length; index++)
        {
            var wait = _pending[index];
            if (wait is null || wait.IsCompleted)
            {
                wait = _sources[index](_cancellationToken);
                _pending[index] = wait;
            }

            waits[index] = wait;
        }

        await Task.WhenAny(waits).ConfigureAwait(false);
        return !_cancellationToken.IsCancellationRequested;
    }
}
