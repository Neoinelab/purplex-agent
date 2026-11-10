using System.Collections.Concurrent;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Offsets;

namespace Purplex.Agent.Injection.Symbols;

/// <summary>시간 초과 뒤의 결과를 버린다. 네이티브 자원은 호출이 돌아온 뒤 작업 스레드가 정리한다.</summary>
internal sealed class WorkerSymbolSession : ISymbolSession
{
    private readonly BlockingCollection<string> _requests = new(1);
    private readonly BlockingCollection<uint?> _answers = new(1);
    private readonly CancellationTokenSource _stopped = new();
    private readonly IAgentLog _log;
    private readonly ITimer _timer;
    private int _timedOut;
    private int _reported;
    private int _disposed;

    public WorkerSymbolSession(Func<ISymbolSession> open, TimeProvider clock, IAgentLog log)
    {
        _log = log;
        _timer = clock.CreateTimer(_ => Expire(), null, TimeSpan.FromSeconds(300), Timeout.InfiniteTimeSpan);
        var thread = new Thread(() => Work(open)) { IsBackground = true, Name = "Purplex symbols" };
        thread.Start();
    }

    public uint? Find(string decoratedName)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        try
        {
            _requests.Add(decoratedName, _stopped.Token);
            var answer = _answers.Take(_stopped.Token);
            return Volatile.Read(ref _timedOut) == 0 ? answer : null;
        }
        catch (OperationCanceledException)
        {
            ReportTimeout();
            return null;
        }
        catch (InvalidOperationException)
        {
            ReportTimeout();
            return null;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _timer.Dispose();
            _stopped.Cancel();
            _requests.CompleteAdding();
        }
    }

    private void Expire()
    {
        Volatile.Write(ref _timedOut, 1);
        _stopped.Cancel();
    }

    private void ReportTimeout()
    {
        if (Volatile.Read(ref _timedOut) != 0 && Interlocked.Exchange(ref _reported, 1) == 0)
        {
            _log.Error("심볼 조회가 제한 시간 300초를 넘었습니다");
        }
    }

    private void Work(Func<ISymbolSession> open)
    {
        try
        {
            using var session = open();
            foreach (var name in _requests.GetConsumingEnumerable(_stopped.Token))
            {
                var value = session.Find(name);
                _answers.Add(value, _stopped.Token);
            }
        }
        catch (OperationCanceledException) when (_stopped.IsCancellationRequested)
        {
            // 종료와 시간 초과 모두 늦은 결과를 버린다.
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _log.Warning($"심볼 조회를 끝내지 못했습니다: {exception.GetType().Name}");
        }
        finally
        {
            _requests.CompleteAdding();
            _answers.CompleteAdding();
        }
    }
}
