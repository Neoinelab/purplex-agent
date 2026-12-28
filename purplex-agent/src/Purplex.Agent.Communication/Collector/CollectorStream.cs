using Google.Protobuf;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Communication.Collector;

/// <summary>
/// 스트림 하나의 자리. gRPC 스트림에는 동시에 쓸 수 없어, 동시에 보내는 새 이벤트와 WAL 이벤트(Stored)의 자리를 나눈다(BR-43).
/// </summary>
internal readonly record struct CollectorStreamSlot(CollectorChannel Channel, string Address, bool Stored);

/// <summary>
/// 자리 하나에 열린 스트림(COLL-001 BR-43·BR-51·BR-52). 쓴 수와 연 시각을 들고, 닫을 때 Collector 응답의 수를 로그로 남긴다.
/// 끝나면 빌린 연결을 돌려준다. 끝은 닫기, 버리기, 멈출 때 포기하기 중 하나이고 연결은 한 번만 돌려준다.
/// </summary>
internal sealed class CollectorStream
{
    private static readonly TimeSpan CloseLimit = TimeSpan.FromMilliseconds(10000);

    private readonly CollectorStreamCall _call;
    private readonly CollectorLinkLease _lease;
    private int _finished;
    private volatile bool _givenUp;

    public CollectorStream(CollectorStreamSlot slot, CollectorLinkLease lease, DateTimeOffset openedAt)
    {
        Slot = slot;
        _lease = lease;
        OpenedAt = openedAt;
        _call = CollectorStreamCall.Open(lease.Invoker, slot.Channel);
    }

    public CollectorStreamSlot Slot { get; }

    public CollectorChannel Channel => Slot.Channel;

    public string Address => Slot.Address;

    public DateTimeOffset OpenedAt { get; }

    public long Written { get; private set; }

    public async Task WriteAsync(IMessage message, CancellationToken cancellationToken)
    {
        await _call.WriteAsync(message, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
        Written++;
    }

    /// <summary>
    /// 오류가 난 스트림을 응답을 기다리지 않고 버린다. 연결도 더 쓰지 않는다(BR-52).
    /// Collector가 먼저 닫아 닫기 응답이 이미 와 있으면 쓴 수와 비교해, 받지 못한 이벤트가 있으면 경고한다.
    /// </summary>
    public void Drop(IAgentLog log)
    {
        WarnIfShort(log);
        Finish(broken: true);
    }

    /// <summary>멈출 때 닫기 응답을 더 기다리지 않는다. 실패로 세지 않고 로그도 남기지 않는다(BR-78).</summary>
    public void GiveUp()
    {
        _givenUp = true;
        Finish(broken: false);
    }

    /// <summary>요청 쪽을 끝내고 응답을 10,000ms까지 기다린다. 이미 보냄으로 돌려준 결과는 바꾸지 않는다(BR-51, Q14).</summary>
    public async Task CloseAsync(TimeProvider clock, IAgentLog log)
    {
        // 시간 제한 타이머를 닫기 전에 만들어 가짜 시계를 옮기는 시험과 실제 시계가 같은 순서로 동작하게 한다.
        using var limit = new CancellationTokenSource(CloseLimit, clock);
        try
        {
            await _call.CompleteAsync().WaitAsync(limit.Token).ConfigureAwait(false);
            var summary = await _call.ResponseAsync.WaitAsync(limit.Token).ConfigureAwait(false);
            var tally = new CollectorStreamTally(Written, summary.AcceptedCount, summary.FailedCount);
            log.Information(CollectorLogText.StreamClosed(Channel, Address, tally));
            if (tally.IsShort)
            {
                log.Warning(CollectorLogText.StreamShort(Channel, Address, tally));
            }
        }
        catch (Exception exception) when (!_givenUp)
        {
            var cause = limit.IsCancellationRequested ? CollectorCause.CloseTimeout : CollectorFailureText.Of(exception);
            log.Warning(CollectorLogText.CloseFailed(Channel, Address, cause));
        }
        catch (Exception) when (_givenUp)
        {
            // 멈추는 중에 포기한 닫기다. 남길 것이 없다.
        }
        finally
        {
            Finish(broken: false);
        }
    }

    private void WarnIfShort(IAgentLog log)
    {
        var response = _call.ResponseAsync;
        if (!response.IsCompletedSuccessfully)
        {
            return;
        }

        var summary = response.Result;
        var tally = new CollectorStreamTally(Written, summary.AcceptedCount, summary.FailedCount);
        if (tally.IsShort)
        {
            log.Warning(CollectorLogText.StreamShort(Channel, Address, tally));
        }
    }

    private void Finish(bool broken)
    {
        if (Interlocked.Exchange(ref _finished, 1) == 1)
        {
            return;
        }

        _call.Release();
        _lease.Release(broken);
    }
}
