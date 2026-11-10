using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Injection.Symbols;

namespace Purplex.Agent.Injection.Tests;

public sealed class SymbolWorkerTests
{
    [Fact]
    [Trait("Scenario", "LDAP-003/S-12")]
    public void Open_MissingSdkDebugger_ReturnsNoPositionAndWarns()
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Root, "symsrv.dll"), "unused");
        var log = new ListAgentLog();
        var source = new SymbolWorkerSource(new WindowsSymbolSource(folder.Root, log), TimeProvider.System, log);
        using var session = source.Open(new SymbolSessionRequest("srv*C:\\Symbols", "unused.dll"));

        var position = session.Find("Example");

        Assert.Null(position);
        Assert.Contains($"dbghelp.dll이 없어 심볼을 조회할 수 없습니다 ({Path.Combine(folder.Root, "dbghelp.dll")})", log.Warnings);
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-17")]
    public async Task Find_NativeInitializationFails_LaterLookupsDoNotWaitForDeadline()
    {
        var log = new ListAgentLog();
        var clock = new ManualTimeProvider();
        var source = new SymbolWorkerSource(new FailingSymbols(), clock, log);
        using var session = source.Open(new SymbolSessionRequest("cache", "image.dll"));

        var results = await Task.Run(() => Enumerable.Range(0, 3).Select(_ => session.Find("Example")).ToArray())
            .WaitAsync(TimeSpan.FromSeconds(5));

        Assert.All(results, value => Assert.Null(value));
        Assert.Single(log.Warnings);
        Assert.Empty(log.Errors);
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-16")]
    public void Open_MissingSymbolServer_ReturnsNoPositionAndWarns()
    {
        using var folder = new TempFolder();
        var log = new ListAgentLog();
        var source = new SymbolWorkerSource(new WindowsSymbolSource(folder.Root, log), TimeProvider.System, log);
        using var session = source.Open(new SymbolSessionRequest("srv*C:\\Symbols", "unused.dll"));

        var position = session.Find("Example");

        Assert.Null(position);
        Assert.Contains($"symsrv.dll이 없어 심볼을 조회할 수 없습니다 ({Path.Combine(folder.Root, "symsrv.dll")})", log.Warnings);
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-17")]
    public async Task Find_NativeCallBlocked_ReturnsAtDeadlineAndDiscardsLateResult()
    {
        var clock = new ManualTimeProvider();
        var log = new ListAgentLog();
        using var native = new PausedSymbols();
        var source = new SymbolWorkerSource(native, clock, log);
        using var session = source.Open(new SymbolSessionRequest("cache", "image.dll"));
        var finding = Task.Run(() => session.Find("Example"));
        await native.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        clock.Advance(TimeSpan.FromSeconds(300));
        var result = await finding.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Null(result);
        Assert.Null(session.Find("Example"));
        Assert.Equal("심볼 조회가 제한 시간 300초를 넘었습니다", Assert.Single(log.Errors));
        native.Release();
        await native.Completed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Single(native.Threads.Distinct());
        Assert.DoesNotContain(Environment.CurrentManagedThreadId, native.Threads);
    }

    private sealed class PausedSymbols : ISymbolSource, ISymbolSession
    {
        private readonly ManualResetEventSlim _release = new();

        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public List<int> Threads { get; } = [];

        public ISymbolSession Open(SymbolSessionRequest request)
        {
            Threads.Add(Environment.CurrentManagedThreadId);
            return this;
        }

        public uint? Find(string decoratedName)
        {
            Threads.Add(Environment.CurrentManagedThreadId);
            Entered.TrySetResult();
            if (!_release.Wait(TimeSpan.FromSeconds(15)))
            {
                throw new TimeoutException("시험의 해제 신호를 받지 못했습니다");
            }

            return 123;
        }

        public void Release() => _release.Set();

        public void Dispose()
        {
            Threads.Add(Environment.CurrentManagedThreadId);
            Completed.TrySetResult();
        }
    }

    private sealed class FailingSymbols : ISymbolSource
    {
        public ISymbolSession Open(SymbolSessionRequest request) => throw new InvalidOperationException("초기화 실패 흉내");
    }
}
