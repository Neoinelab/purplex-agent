using System.Text;
using Purplex.Agent.Communication.Pipes;

namespace Purplex.Agent.Communication.Tests;

/// <summary>
/// RPC 파이프 인스턴스 대역. 시험이 <see cref="Connect"/>로 연결을 만들고 <see cref="SendAsync"/>로 조각을 보낸다.
/// 계약(Communication.Pipes): <c>IRpcPipeListener : IEventPipeListener</c>가 <c>bool TryGetClientProcessId(out uint processId, out int errorCode)</c>를 가진다.
/// </summary>
internal sealed class ScriptedRpcListener : IRpcPipeListener
{
    private readonly object _gate = new();
    private readonly Queue<byte[]?> _chunks = new();
    private readonly SemaphoreSlim _available = new(0);
    private readonly TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource _idle = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ScriptedRpcListener(uint processId, int pidErrorCode = 0)
    {
        ProcessId = processId;
        PidErrorCode = pidErrorCode;
    }

    public uint ProcessId { get; }

    public int PidErrorCode { get; }

    public bool Disconnected { get; private set; }

    public void Connect() => _connected.TrySetResult();

    /// <summary>조각을 보내고, 서버가 그 조각을 처리한 뒤 다시 읽으려고 기다릴 때까지 기다린다.</summary>
    public Task SendAsync(byte[] chunk) => Enqueue(chunk);

    public Task SendAsync(string text) => Enqueue(Encoding.UTF8.GetBytes(text));

    public Task CloseAsync() => Enqueue(null);

    /// <summary>끊김을 알리고 기다리지 않는다. 서버가 다음 인스턴스를 만들러 가는 시험에 쓴다.</summary>
    public void Hangup()
    {
        lock (_gate)
        {
            _chunks.Enqueue(null);
        }

        _available.Release();
    }

    public Task WaitForConnectionAsync(CancellationToken cancellationToken) => _connected.Task.WaitAsync(cancellationToken);

    public bool TryGetClientProcessId(out uint processId, out int errorCode)
    {
        processId = PidErrorCode == 0 ? ProcessId : 0;
        errorCode = PidErrorCode;
        return PidErrorCode == 0;
    }

    public async Task<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_chunks.Count == 0)
            {
                _idle.TrySetResult();
            }
        }

        await _available.WaitAsync(cancellationToken);
        byte[]? chunk;
        lock (_gate)
        {
            chunk = _chunks.Dequeue();
        }

        if (chunk is null)
        {
            return 0;
        }

        chunk.CopyTo(buffer);
        return chunk.Length;
    }

    public void Disconnect() => Disconnected = true;

    public void Dispose()
    {
    }

    private Task Enqueue(byte[]? chunk)
    {
        Task idle;
        lock (_gate)
        {
            _idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            idle = _idle.Task;
            _chunks.Enqueue(chunk);
        }

        _available.Release();
        return idle.WaitAsync(TimeSpan.FromSeconds(10));
    }
}

/// <summary>RPC 파이프 창구 대역. 만들기 요청(이름, 최대 인스턴스 수)을 기록하고, 미리 준비한 인스턴스를 차례로 내준다. 다 쓰면 연결이 오지 않는 인스턴스를 낸다.</summary>
internal sealed class ScriptedRpcPipePort : IRpcPipePort
{
    private readonly object _gate = new();
    private readonly List<(string Name, int MaxInstances)> _created = [];
    private readonly Queue<ScriptedRpcListener> _listeners;
    private readonly HashSet<int> _failCalls;
    private int _calls;

    public ScriptedRpcPipePort(IEnumerable<ScriptedRpcListener>? listeners = null, IEnumerable<int>? failOnCalls = null)
    {
        _listeners = new Queue<ScriptedRpcListener>(listeners ?? []);
        _failCalls = [.. failOnCalls ?? []];
    }

    public IReadOnlyList<(string Name, int MaxInstances)> Created
    {
        get
        {
            lock (_gate)
            {
                return [.. _created];
            }
        }
    }

    public IRpcPipeListener Create(string pipeName, int maxInstances)
    {
        lock (_gate)
        {
            _calls++;
            _created.Add((pipeName, maxInstances));
            if (_failCalls.Remove(_calls))
            {
                throw new IOException("파이프 만들기 실패 흉내");
            }

            return _listeners.Count > 0 ? _listeners.Dequeue() : new ScriptedRpcListener(0);
        }
    }
}
