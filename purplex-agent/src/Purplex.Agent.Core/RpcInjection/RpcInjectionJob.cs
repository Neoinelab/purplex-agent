using System.Threading.Channels;
using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>통로 준비 뒤 알림·전체 조회·정기 후보를 한 대기열로 모아 정해진 수의 작업이 함께 처리한다.</summary>
public sealed class RpcInjectionJob : IProcessCandidateSink, IDisposable
{
    private readonly RpcInjectionOptions _options;
    private readonly RpcInjectionQueue _queue;
    private readonly RpcCandidateExecution _execution;
    private int _started;
    private int _accepting;

    public RpcInjectionJob(RpcInjectionOptions options)
    {
        _options = options;
        _queue = new RpcInjectionQueue(options.Clock, options.Log);
        _execution = new RpcCandidateExecution(options);
        if (options.Probe is { } probe)
        {
            probe.ScanCompleted += OnScanCompleted;
        }
    }

    public int PendingCount => _queue.Count;

    public int AttemptedCount => _execution.AttemptedCount;

    public void Offer(ProcessEntry entry) => Enqueue(new RpcCandidate(entry, FromProbe: false));

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            return;
        }

        using var stopping = cancellationToken.Register(Dispose);

        try
        {
            while (!_options.Readiness.IsReady)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), _options.Clock, cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            Volatile.Write(ref _accepting, 1);
            await RegisterNotificationsAsync(cancellationToken).ConfigureAwait(false);
            OfferExisting(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            _options.Probe?.Start();
            if (_queue.Count == 0)
            {
                _execution.FinishInitialDiscovery();
            }

            // 주입 시도는 스레드를 붙잡고 기다리므로 작업마다 따로 시작해야 함께 돈다.
            var workers = Enumerable.Range(0, _options.MaxConcurrentCandidates)
                .Select(_ => Task.Run(() => ProcessCandidatesAsync(cancellationToken), CancellationToken.None));
            await Task.WhenAll(workers).ConfigureAwait(false);
        }
        catch (Exception exception) when (cancellationToken.IsCancellationRequested && exception is OperationCanceledException or ChannelClosedException)
        {
            // 중지는 남은 후보를 실행하지 않는 정상 종료다. 취소가 읽기와 겹치면 닫힌 대기열 예외가 먼저 올 수 있다.
        }
        finally
        {
            Dispose();
            await StopNotificationsAsync().ConfigureAwait(false);
            if (_options.Probe is { } probe)
            {
                await probe.StopAsync().ConfigureAwait(false);
            }
        }
    }

    public void Dispose()
    {
        Volatile.Write(ref _accepting, 0);
        _queue.Close();
        if (_options.Probe is { } probe)
        {
            probe.ScanCompleted -= OnScanCompleted;
        }
    }

    private void OnScanCompleted(object? sender, ScanResult result)
    {
        foreach (var process in result.Of(ProcessClass.Missing))
        {
            if (process.ProcessId is > 0 and <= int.MaxValue)
            {
                Enqueue(new RpcCandidate(new ProcessEntry((int)process.ProcessId, process.Name), FromProbe: true));
            }
        }
    }

    private void Enqueue(RpcCandidate candidate)
    {
        if (Volatile.Read(ref _accepting) != 0 && _options.Target.IncludesProcess(candidate.Entry.ProcessId))
        {
            _queue.Offer(candidate);
        }
    }

    private async Task RegisterNotificationsAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (!await _options.Notifications.StartAsync(this, cancellationToken).ConfigureAwait(false))
            {
                _options.Log.Warning("RPC 새 프로세스 알림 등록에 실패했습니다. 전체 조회와 정기 조사는 계속합니다");
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            _options.Log.Warning($"RPC 새 프로세스 알림 등록 중 예외 ({exception.GetType().Name})");
        }
    }

    private void OfferExisting(CancellationToken cancellationToken)
    {
        try
        {
            var listing = _options.Processes.ListProcesses(cancellationToken);
            if (listing.Entries is null)
            {
                _options.Log.Warning($"RPC 주입 후보 목록을 읽지 못했습니다 (오류 {listing.ErrorCode})");
                return;
            }

            foreach (var entry in listing.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Offer(entry);
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            _options.Log.Warning($"RPC 주입 후보 조회 중 예외 ({exception.GetType().Name})");
        }
    }

    private async Task ProcessCandidatesAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var candidate = await _queue.ReadAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await ExecuteSafelyAsync(candidate, cancellationToken).ConfigureAwait(false);
            if (_queue.Complete(candidate.Entry.ProcessId))
            {
                _execution.FinishInitialDiscovery();
            }
        }
    }

    private async Task ExecuteSafelyAsync(RpcCandidate candidate, CancellationToken cancellationToken)
    {
        try
        {
            await _execution.RunAsync(candidate, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            _options.Log.Warning($"RPC 주입 후보 처리 중 예외 (PID {candidate.Entry.ProcessId}, {exception.GetType().Name})");
        }
    }

    private async Task StopNotificationsAsync()
    {
        try
        {
            await _options.Notifications.StopAsync().ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _options.Log.Warning($"RPC 새 프로세스 알림 종료 중 예외 ({exception.GetType().Name})");
        }
    }
}
