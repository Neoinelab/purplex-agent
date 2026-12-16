using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Communication.Collector;

/// <summary>
/// 열린 스트림(채널·노드마다 하나)과 배경에서 닫는 중인 스트림(COLL-001 BR-51). 닫기는 보내기를 기다리게 하지 않는다.
/// 멈출 때는 모두 닫되 5,000ms가 지나면 응답을 더 기다리지 않는다(BR-78).
/// </summary>
internal sealed class CollectorStreamSet
{
    private static readonly TimeSpan StopLimit = TimeSpan.FromMilliseconds(5000);

    private readonly object _gate = new();
    private readonly Dictionary<(CollectorChannel Channel, string Address), CollectorStream> _open = [];
    private readonly Dictionary<CollectorStream, Task> _closing = [];
    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;

    public CollectorStreamSet(TimeProvider clock, IAgentLog log)
    {
        _clock = clock;
        _log = log;
    }

    public CollectorStream? Find(CollectorChannel channel, string address)
    {
        lock (_gate)
        {
            return _open.GetValueOrDefault((channel, address));
        }
    }

    public void Add(CollectorStream stream)
    {
        lock (_gate)
        {
            _open[(stream.Channel, stream.Address)] = stream;
        }
    }

    /// <summary>오류가 난 스트림을 응답을 기다리지 않고 버린다(BR-52).</summary>
    public void Drop(CollectorStream stream)
    {
        Detach(stream);
        stream.Drop(_log);
    }

    /// <summary>스트림을 목록에서 빼고 배경에서 닫는다. 다음 이벤트는 새 스트림을 연다.</summary>
    public void Close(CollectorStream stream)
    {
        Detach(stream);
        var closing = Task.Run(() => stream.CloseAsync(_clock, _log));
        lock (_gate)
        {
            _closing[stream] = closing;
        }

        _ = closing.ContinueWith(
            _ =>
            {
                lock (_gate)
                {
                    _closing.Remove(stream);
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.None,
            TaskScheduler.Default);
    }

    /// <summary>채널의 전송 대상에서 빠진 노드의 스트림을 배경에서 닫는다. 실패로 세지 않는다(BR-40).</summary>
    public void CloseOutside(CollectorChannel channel, IReadOnlyList<string> targets)
    {
        List<CollectorStream> leaving;
        lock (_gate)
        {
            leaving = [.. _open.Values.Where(stream => stream.Channel == channel && !targets.Contains(stream.Address, StringComparer.Ordinal))];
        }

        leaving.ForEach(Close);
    }

    /// <summary>열린 스트림을 모두 닫고, 진행 중이던 닫기와 합쳐 5,000ms까지 기다린다. 넘으면 남은 것을 포기한다.</summary>
    public async Task CloseAllAsync(CancellationToken cancellationToken)
    {
        List<CollectorStream> open;
        lock (_gate)
        {
            open = [.. _open.Values];
        }

        open.ForEach(Close);
        Task[] pending;
        lock (_gate)
        {
            pending = [.. _closing.Values];
        }

        if (pending.Length == 0)
        {
            return;
        }

        using var limit = new CancellationTokenSource(StopLimit, _clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            await Task.WhenAll(pending).WaitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            GiveUpAll();
        }
    }

    /// <summary>열린 스트림과 닫는 중인 스트림을 기다리지 않고 모두 놓는다.</summary>
    public void GiveUpAll()
    {
        List<CollectorStream> all;
        lock (_gate)
        {
            all = [.. _open.Values, .. _closing.Keys];
            _open.Clear();
        }

        all.ForEach(stream => stream.GiveUp());
    }

    private void Detach(CollectorStream stream)
    {
        lock (_gate)
        {
            var key = (stream.Channel, stream.Address);
            if (_open.TryGetValue(key, out var current) && ReferenceEquals(current, stream))
            {
                _open.Remove(key);
            }
        }
    }
}
