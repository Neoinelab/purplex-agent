using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Runtime;

/// <summary>
/// 파이프 서버가 받은 줄은 producer 입구로, 연결 변화는 적용 추적과 보고 대기로 넘긴다(BR-61).
/// 읽기 스레드를 막지 않도록 줄 처리는 버퍼에 넣기까지만 한다.
/// </summary>
public sealed class PipeEventObserver : IPipeServerObserver
{
    private readonly EventProducer _producer;
    private readonly ApplyTracker _tracker;
    private readonly ProtectionWaiter _waiter;

    public PipeEventObserver(EventProducer producer, ApplyTracker tracker, ProtectionWaiter waiter)
    {
        _producer = producer;
        _tracker = tracker;
        _waiter = waiter;
    }

    public void LineReceived(ReadOnlyMemory<byte> line) => _producer.Accept(line.Span);

    public void ConnectionChanged(bool connected)
    {
        _tracker.SetConnected(connected);
        _waiter.OnConnectionChanged(connected);
    }
}
