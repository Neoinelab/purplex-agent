using System.Collections.Concurrent;
using System.Diagnostics;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Injection.Processes;
using Xunit.Abstractions;

namespace Purplex.Agent.Integration.Tests;

public sealed class ProcessCreationReadIntegrationTests(ITestOutputHelper output)
{
    // Scenario: RPC-002/S-78 실제 Windows의 생성 알림과 프로세스 정보를 읽는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-78")]
    public async Task Watch_TestProcessCreation_ReadsNotificationAndCreationTimeWithoutInjection()
    {
        var log = new ListAgentLog();
        using var source = new WindowsProcessCreationSource(new WindowsProcessWatchPort(), TimeProvider.System, log);
        var sink = new ReadOnlySink();
        Process? process = null;
        try
        {
            Assert.True(await source.StartAsync(sink, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(15)));
            process = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                Arguments = "/d /c ping -n 30 127.0.0.1 > nul",
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            Assert.NotNull(process);

            var detail = new WindowsProcessInfoPort().ReadDetail(process.Id, CancellationToken.None);
            var observed = SpinWait.SpinUntil(() => sink.Entries.Any(entry => entry.ProcessId == process.Id), TimeSpan.FromSeconds(15));

            Assert.True(observed, $"생성 알림 {sink.Entries.Length}개를 받았지만 시험 PID를 찾지 못했습니다. {string.Join(" | ", log.All)}");
            Assert.True(detail.Exists);
            Assert.Equal(process.StartTime.ToUniversalTime().ToFileTimeUtc(), detail.CreationTime);
            Assert.False(string.IsNullOrWhiteSpace(detail.ImagePath));
        }
        finally
        {
            try
            {
                await source.StopAsync().WaitAsync(TimeSpan.FromSeconds(10));
            }
            finally
            {
                output.WriteLine("생성 알림 {0}개, 경고 {1}개.", sink.Entries.Length, log.Warnings.Count);
                foreach (var warning in log.Warnings)
                {
                    output.WriteLine(warning);
                }

                if (process is not null)
                {
                    try
                    {
                        if (!process.HasExited)
                        {
                            process.Kill(entireProcessTree: true);
                            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                        }
                    }
                    finally
                    {
                        process.Dispose();
                    }

                }
            }
        }
    }

    private sealed class ReadOnlySink : IProcessCandidateSink
    {
        private readonly ConcurrentQueue<ProcessEntry> _entries = new();

        public ProcessEntry[] Entries => _entries.ToArray();

        public void Offer(ProcessEntry entry) => _entries.Enqueue(entry);
    }
}
