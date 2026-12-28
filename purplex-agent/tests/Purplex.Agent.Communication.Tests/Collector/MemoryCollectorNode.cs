using Google.Protobuf;
using Grpc.Core;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>노드 주소 하나의 동작과 기록. 동작은 시험이 언제든 바꿀 수 있고 다음 호출부터 적용된다.</summary>
public sealed class MemoryCollectorNode
{
    private readonly object _gate = new();
    private readonly MemoryCollectorLinks _owner;
    private readonly List<MemoryCollectorCall> _streams = [];
    private readonly List<string> _unaryMethods = [];
    private readonly List<byte[]> _failedWrites = [];
    private int _connectAttempts;
    private int _links;
    private int _closedLinks;

    internal MemoryCollectorNode(string address, MemoryCollectorLinks owner)
    {
        Address = address;
        _owner = owner;
    }

    public string Address { get; }

    /// <summary>참이면 연결이 gRPC Unavailable("refused")로 곧바로 실패한다.</summary>
    public bool RefuseConnect { get; set; }

    /// <summary>참이면 연결이 취소될 때까지 끝나지 않는다.</summary>
    public bool HangConnect { get; set; }

    /// <summary>값이 있으면 이 작업이 끝날 때까지 연결이 맺어지지 않는다.</summary>
    public Task? ConnectGate { get; set; }

    /// <summary>참이면 쓰기가 취소되거나 스트림이 버려질 때까지 끝나지 않는다.</summary>
    public bool HangWrite { get; set; }

    /// <summary>값이 있으면 쓰기마다 이 예외를 던진다(연결 끊김 등).</summary>
    public Exception? WriteFailure { get; set; }

    /// <summary>닫기 응답의 (받은 수, 실패한 수). 정하지 않으면 그 스트림에 쓴 수와 0이다.</summary>
    public (long Accepted, long Failed)? Summary { get; set; }

    /// <summary>참이면 닫기 응답을 돌려주지 않는다.</summary>
    public bool HangClose { get; set; }

    /// <summary>GetClusterMembers에 돌려줄 구성원.</summary>
    public IReadOnlyList<(string NodeId, string Ip, int GrpcPort)> Members { get; set; } = [];

    public int ConnectAttempts => Volatile.Read(ref _connectAttempts);

    public int Links => Volatile.Read(ref _links);

    public int ClosedLinks => Volatile.Read(ref _closedLinks);

    public IReadOnlyList<MemoryCollectorCall> Streams
    {
        get { lock (_gate) { return [.. _streams]; } }
    }

    public IReadOnlyList<string> UnaryMethods
    {
        get { lock (_gate) { return [.. _unaryMethods]; } }
    }

    internal void CountLink() => Interlocked.Increment(ref _links);

    internal void CountClosedLink() => Interlocked.Increment(ref _closedLinks);

    internal async Task ConnectAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _connectAttempts);
        if (RefuseConnect)
        {
            throw new RpcException(new Status(StatusCode.Unavailable, "refused"));
        }

        if (HangConnect)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
        }

        if (ConnectGate is { } gate)
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    internal MemoryCollectorCall Open(string method)
    {
        var stream = new MemoryCollectorCall(method, this, _owner.Now);
        lock (_gate)
        {
            _streams.Add(stream);
        }

        return stream;
    }

    /// <summary>쓰기가 실패한 메시지(실패한 노드에 무엇을 보내려 했는지 본다).</summary>
    public IReadOnlyList<byte[]> FailedWrites
    {
        get { lock (_gate) { return [.. _failedWrites]; } }
    }

    internal void FailedWrite(byte[] message)
    {
        lock (_gate)
        {
            _failedWrites.Add(message);
        }
    }

    internal void Delivered(MemoryCollectorCall stream, byte[] message) =>
        _owner.Delivered(new MemoryDelivery(Address, stream.Method, message, _owner.Now));

    internal async Task<byte[]> MembersAsync(string method, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _unaryMethods.Add(method);
        }

        if (RefuseConnect)
        {
            throw new RpcException(new Status(StatusCode.Unavailable, "refused"));
        }

        if (HangConnect)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
        }

        var reply = new Purplex.Agent.Grpc.ClusterMembersReply();
        foreach (var (nodeId, ip, port) in Members)
        {
            reply.Members.Add(new Purplex.Agent.Grpc.CollectorMember { NodeId = nodeId, Ip = ip, GrpcPort = port });
        }

        return reply.ToByteArray();
    }
}
