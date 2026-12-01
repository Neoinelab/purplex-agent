using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Logging;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

public sealed class ShutdownWarningLifetimeFeature
{
    private const string Warning = "RPC 종료 전달 수명 시험 경고";

    // Scenario: RPC-002/S-76 중지 뒤 다음 주입을 시작하지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-76")]
    public async Task Run_ConsoleHostHasPendingWarning_DrainsBeforeLogSessionCloses()
    {
        // Given
        using var harness = AgentHarness.WithEmptyApplicationFolder();
        using var state = new LifetimeState();
        using var stop = new CancellationTokenSource();
        var logDirectory = harness.Workspace.CreateDirectory("warning-lifetime");
        harness.EnvironmentVariables["PURPLEX_Agent__LogPath"] = Path.Combine(logDirectory, "agent-.log");
        var environment = harness.CreateEnvironment();
        var factory = new AgentHostFactory(environment, new HostStartSignal(), services =>
        {
            services.AddSingleton<IAgentLog>(provider => new DelayedFileWarningLog(provider.GetRequiredService<Serilog.ILogger>(), state));
            services.AddSingleton<ShutdownWarnings>();
            services.AddSingleton(_ => new DisposalEntry(state));
            services.AddHostedService(provider =>
            {
                var warnings = provider.GetRequiredService<ShutdownWarnings>();
                _ = provider.GetRequiredService<DisposalEntry>();
                return new WarningLifecycleService(warnings, state);
            });
        });
        var runner = new HostRunner(environment, new AgentLogOpener(harness.Captured.Streams, TimeProvider.System), factory);
        var running = runner.RunAsync([], stop.Token);
        try
        {
            await state.Requested.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(state.WarningEntered.Wait(TimeSpan.FromSeconds(5)));
            // When
            await stop.CancelAsync();
            await state.Disposing.Task.WaitAsync(TimeSpan.FromSeconds(5));
            // Then
            Assert.False(running.IsCompleted);
            Assert.False(state.LogDisposed);
            Assert.False(state.Delivery.IsCompleted);
            state.Release.Set();
            Assert.Equal(0, await running.WaitAsync(TimeSpan.FromSeconds(10)));
            await state.Delivery.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(state.LogDisposed);
            Assert.False(state.UsedAfterDispose);
            var lines = Directory.GetFiles(logDirectory, "agent-*.log").SelectMany(File.ReadAllLines);
            Assert.Single(lines, line => line.Contains(Warning, StringComparison.Ordinal));
        }
        finally
        {
            state.Release.Set();
            await stop.CancelAsync();
            await running.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    private sealed class WarningLifecycleService(ShutdownWarnings warnings, LifetimeState state) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            state.Delivery = warnings.RequestWarning(Warning);
            state.Requested.TrySetResult();
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class DelayedFileWarningLog(Serilog.ILogger logger, LifetimeState state) : IAgentLog, IDisposable
    {
        private readonly SerilogAgentLog _forwarder = new(logger);

        public void Information(string message) => _forwarder.Information(message);

        public void Error(string message) => _forwarder.Error(message);

        public void Critical(string message) => _forwarder.Critical(message);

        public void Warning(string message)
        {
            state.WarningEntered.Set();
            Assert.True(state.Release.Wait(TimeSpan.FromSeconds(30)));
            state.UsedAfterDispose = state.LogDisposed;
            _forwarder.Warning(message);
        }

        public void Dispose() => state.LogDisposed = true;
    }

    private sealed class DisposalEntry(LifetimeState state) : IDisposable, IAsyncDisposable
    {
        public void Dispose() => state.Disposing.TrySetResult();

        public ValueTask DisposeAsync()
        {
            state.Disposing.TrySetResult();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class LifetimeState : IDisposable
    {
        public ManualResetEventSlim WarningEntered { get; } = new(false);

        public ManualResetEventSlim Release { get; } = new(false);

        public TaskCompletionSource Requested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Disposing { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Delivery { get; set; } = Task.CompletedTask;

        public bool LogDisposed { get; set; }

        public bool UsedAfterDispose { get; set; }

        public void Dispose()
        {
            Release.Set();
            WarningEntered.Dispose();
            Release.Dispose();
        }
    }
}
