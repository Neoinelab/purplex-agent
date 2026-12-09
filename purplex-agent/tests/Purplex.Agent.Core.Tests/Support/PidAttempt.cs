using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>PID마다 결과를 정하는 주입 시도 대역. 정하지 않은 PID는 성공한다.</summary>
internal sealed class PidAttempt : IInjectionAttempt, IDisposable
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, AttemptResult> _results = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, Exception> _failures = new();
    private readonly System.Collections.Concurrent.ConcurrentQueue<int> _calls = new();
    private readonly ManualResetEventSlim _release = new(false);
    private volatile int _held;

    public ManualResetEventSlim Held { get; } = new(false);

    public void Returns(int processId, AttemptResult result) => _results[processId] = result;

    public void Throws(int processId, Exception failure) => _failures[processId] = failure;

    public void Hold(int processId) => _held = processId;

    public void Release() => _release.Set();

    public int CountOf(int processId) => _calls.Count(call => call == processId);

    public ProtectionRead ReadProtection(InjectionRequest request) => ProtectionRead.No;

    public AttemptResult Run(InjectionRequest request)
    {
        _calls.Enqueue(request.ProcessId);
        if (request.ProcessId == _held)
        {
            Held.Set();
            Assert.True(_release.Wait(TimeSpan.FromSeconds(10)));
        }

        return _failures.TryGetValue(request.ProcessId, out var failure)
            ? throw failure
            : _results.GetValueOrDefault(request.ProcessId, AttemptResult.Success);
    }

    public void Dispose()
    {
        _release.Dispose();
        Held.Dispose();
    }
}
