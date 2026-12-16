using Google.Protobuf;
using Grpc.Core;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>클라이언트 스트림 하나의 기록.</summary>
public sealed class MemoryCollectorCall
{
    private readonly object _gate = new();
    private readonly MemoryCollectorNode _node;
    private readonly List<byte[]> _messages = [];
    private readonly TaskCompletionSource _completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _abandoned = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private MemoryStreamEnd _end = MemoryStreamEnd.Open;

    internal MemoryCollectorCall(string method, MemoryCollectorNode node, DateTimeOffset openedAt)
    {
        Method = method;
        _node = node;
        OpenedAt = openedAt;
    }

    public string Method { get; }

    public DateTimeOffset OpenedAt { get; }

    public IReadOnlyList<byte[]> Messages
    {
        get { lock (_gate) { return [.. _messages]; } }
    }

    public MemoryStreamEnd End
    {
        get { lock (_gate) { return _end; } }
    }

    /// <summary>시험이 기다릴 수 있는 닫기 응답 작업. 호출을 연 쪽이 응답을 받는 일과 같다.</summary>
    public Task? Response { get; internal set; }

    /// <summary>Collector가 먼저 닫은 것처럼 닫기 응답을 돌려준다.</summary>
    public void CloseFromServer() => Complete();

    /// <summary>호출을 놓았는가(닫기 응답을 받은 뒤든, 기다리지 않고 버린 것이든).</summary>
    public bool Released => _abandoned.Task.IsCompleted;

    internal async Task WriteAsync(byte[] message, CancellationToken cancellationToken)
    {
        if (_node.WriteFailure is { } failure)
        {
            _node.FailedWrite(message);
            throw failure;
        }

        if (_node.HangWrite)
        {
            await Task.WhenAny(Task.Delay(Timeout.Infinite, cancellationToken), _abandoned.Task).ConfigureAwait(false);
            throw new RpcException(new Status(StatusCode.Cancelled, "쓰기가 취소됨"));
        }

        lock (_gate)
        {
            _messages.Add(message);
        }

        _node.Delivered(this, message);
    }

    internal void Complete()
    {
        lock (_gate)
        {
            if (_end == MemoryStreamEnd.Open)
            {
                _end = MemoryStreamEnd.Completed;
            }
        }

        _completed.TrySetResult();
    }

    internal void Abandon()
    {
        lock (_gate)
        {
            if (_end == MemoryStreamEnd.Open)
            {
                _end = MemoryStreamEnd.Abandoned;
            }
        }

        _abandoned.TrySetResult();
    }

    internal async Task<byte[]> SummaryAsync(CancellationToken cancellationToken)
    {
        await Task.WhenAny(_completed.Task, _abandoned.Task, Task.Delay(Timeout.Infinite, cancellationToken)).ConfigureAwait(false);
        if (!_completed.Task.IsCompleted || _node.HangClose)
        {
            await Task.WhenAny(_abandoned.Task, Task.Delay(Timeout.Infinite, cancellationToken)).ConfigureAwait(false);
            throw new RpcException(new Status(StatusCode.Cancelled, "닫기 응답 없음"));
        }

        var (accepted, failed) = _node.Summary ?? (Messages.Count, 0);
        return new Purplex.Agent.Grpc.IngestSummary { AcceptedCount = accepted, FailedCount = failed }.ToByteArray();
    }
}
