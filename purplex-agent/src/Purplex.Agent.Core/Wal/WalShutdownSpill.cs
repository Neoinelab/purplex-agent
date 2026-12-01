using System.Globalization;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Wal;

/// <summary>멈출 때 옮기기의 로그와 5000ms 상한을 재는 시계.</summary>
public sealed record WalSpillReporting(IAgentLog Log, TimeProvider Clock);

/// <summary>멈출 때 메모리 큐에서 꺼내 옮긴 이벤트 수와 그중 잃은 수(BR-45의 L510·L511).</summary>
public sealed record WalSpillResult(long Moved, long Lost);

/// <summary>
/// 멈출 때 메모리 큐의 이벤트를 채널별 WAL로 옮긴다(PIPE-001 BR-44 3단계·BR-45). 쓰기 작업은 따로 돌고 있어야 한다.
/// 5000ms 안에 쓰지 못한 이벤트는 잃는다. 스트림 닫기와 함께 진행해 멈춤이 호스트 기본 대기 30초 안에 끝나게 한다(BR-47).
/// </summary>
public sealed class WalShutdownSpill
{
    private static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(5000);

    private readonly EventConsumerSources _sources;
    private readonly WalSpillReporting _reporting;

    public WalShutdownSpill(EventConsumerSources sources, WalSpillReporting reporting)
    {
        _sources = sources;
        _reporting = reporting;
    }

    public async Task<WalSpillResult> RunAsync(CancellationToken cancellationToken)
    {
        var lostBefore = _sources.Ldap.LostFromMemoryQueue + _sources.Rpc.LostFromMemoryQueue;
        long taken = 0;
        while (_sources.Queue.TryDequeue(out var item) && item is not null)
        {
            (item.Origin == EventOrigin.Rpc ? _sources.Rpc : _sources.Ldap).EnqueueFromMemoryQueue(item);
            taken++;
        }

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var written = Task.WhenAll(_sources.Ldap.WaitWrittenAsync(stop.Token), _sources.Rpc.WaitWrittenAsync(stop.Token));
        var deadline = Task.Delay(Limit, _reporting.Clock, stop.Token);
        await Task.WhenAny(written, deadline).ConfigureAwait(false);
        if (!written.IsCompletedSuccessfully)
        {
            AbandonAndReport(_sources.Ldap);
            AbandonAndReport(_sources.Rpc);
        }

        await stop.CancelAsync().ConfigureAwait(false);
        var lost = _sources.Ldap.LostFromMemoryQueue + _sources.Rpc.LostFromMemoryQueue - lostBefore;
        var result = new WalSpillResult(Math.Max(0, taken - lost), lost);
        Report(taken, result);
        return result;
    }

    // 그전부터 쓰기 대기열에 있던 이벤트의 잃음은 L510에 넣지 않고 채널마다 L501로 바로 남긴다(BR-45). 60초 제한을 기다리면 멈춘 뒤라 남지 않는다.
    private void AbandonAndReport(EventWal wal)
    {
        var earlier = wal.Abandon();
        if (earlier > 0)
        {
            _reporting.Log.Warning(WalLogText.Lost(wal.Channel, earlier, WalLogText.ShutdownLimitCause));
        }
    }

    // L510·L511은 메모리 큐에서 꺼낸 이벤트만 센다. 그래서 옮김 + 잃음은 꺼낸 수와 같다.
    private void Report(long taken, WalSpillResult result)
    {
        if (result.Lost > 0)
        {
            _reporting.Log.Warning(
                $"멈추는 동안 메모리 큐의 이벤트를 모두 WAL에 옮기지 못했습니다: 옮김 {Text(result.Moved)}개, 잃음 {Text(result.Lost)}개");
        }
        else if (taken > 0)
        {
            _reporting.Log.Information($"멈추며 메모리 큐의 이벤트를 WAL에 옮겼습니다: {Text(result.Moved)}개");
        }
    }

    private static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);
}
