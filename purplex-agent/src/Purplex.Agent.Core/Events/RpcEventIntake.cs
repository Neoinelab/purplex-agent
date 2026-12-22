using System.Globalization;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>
/// RPC 파이프 줄을 읽어 일반 이벤트는 수신 버퍼로, 관리 이벤트는 관리 버퍼로 나눈다(RPC-001 BR-32~33).
/// 줄의 ProcessID가 연결 PID와 다르면 버린다. 서비스 하나가 다른 프로세스 이름으로 적용 보고를 보내는 일을 막으려는 것이다(BR-31).
/// 파이프 서버 여러 개가 동시에 부르므로 버퍼는 잠금으로, 센 값은 원자적으로 다룬다.
/// </summary>
public sealed class RpcEventIntake : IRpcConnectionSource, IBufferedEntries<RpcEventEntry>, IQueueFullSource
{
    private readonly RpcEventLineReader _reader;
    private readonly IAgentLog _foreignLog;
    private readonly IAgentLog _overflowLog;
    private readonly BoundedEventBuffer<RpcEventEntry> _calls;
    private readonly BoundedEventBuffer<RpcEventEntry> _control;
    private readonly int _controlLimit;
    private long _foreignLineCount;

    /// <summary>ProcessID 다름과 관리 버퍼 넘침 로그를 종류별 빈도 제한에 건다(RPC-001 BR-66).</summary>
    public RpcEventIntake(RpcEventLineReader reader, RpcIntakeLimits limits, RpcLogGate gate)
        : this(reader, limits, gate.For)
    {
    }

    private RpcEventIntake(RpcEventLineReader reader, RpcIntakeLimits limits, Func<RpcLogKind, IAgentLog> logFor)
    {
        _reader = reader;
        _foreignLog = logFor(RpcLogKind.ForeignPid);
        _overflowLog = logFor(RpcLogKind.ManagementOverflow);
        _calls = new BoundedEventBuffer<RpcEventEntry>(limits.ReceiveCapacity);
        _control = new BoundedEventBuffer<RpcEventEntry>(limits.ManagementCapacity);
        _controlLimit = limits.ManagementCapacity;
    }

    /// <summary>있으면 연결과 관리 줄(적용·거부·해제 보고)을 사건마다 한 줄씩 진단으로 남긴다. 호출 이벤트는 양이 많아 남기지 않는다.</summary>
    public IDiagnosticTrace? Trace { get; init; }

    public int ReceiveCount => _calls.Count;

    public int ManagementCount => _control.Count;

    public bool ReceiveFull => _calls.QueueFull;

    // 상태 판정이 읽는 가득 참 표시. 같은 일반 이벤트 버퍼를 본다(HEALTH-001 BR-12).
    bool IQueueFullSource.QueueFull => _calls.QueueFull;

    long IQueueFullSource.FullCount => _calls.FullCount;

    /// <summary>읽지 못한 줄, 연결 PID와 다른 줄, 버퍼가 넘쳐 버린 이벤트를 모두 더한 수.</summary>
    public long FailedCount =>
        _reader.FailedCount + Interlocked.Read(ref _foreignLineCount) + _calls.DroppedCount + _control.DroppedCount;

    public IRpcLineSink OpenConnection(uint processId)
    {
        Trace?.Write($"RPC 진단: 파이프 연결을 받았습니다 (연결 PID {processId.ToString(CultureInfo.InvariantCulture)})");
        return new RpcConnectionSink(this, processId);
    }

    public bool TryTakeManagement(out RpcEventEntry? entry) => _control.TryTake(out entry);

    public bool TryTakeGeneral(out RpcEventEntry? entry) => _calls.TryTake(out entry);

    internal void Take(ReadOnlySpan<byte> line, RpcConnectionSink connection, uint connectionProcessId)
    {
        if (!_reader.TryRead(line, out var entry) || entry is null)
        {
            return;
        }

        if (entry.ProcessId != connectionProcessId)
        {
            Trace?.Write($"RPC 진단: 연결 PID와 다른 줄을 버렸습니다 (연결 {connectionProcessId.ToString(CultureInfo.InvariantCulture)}, 줄 {entry.ProcessId.ToString(CultureInfo.InvariantCulture)}, 작업 {entry.Operation})");
            DropForeign(entry.ProcessId, connection, connectionProcessId);
        }
        else if (EventOperations.IsManagement(entry.Operation))
        {
            Trace?.Write(
                $"RPC 진단: 관리 보고를 받았습니다 ({entry.Operation}, 프로세스 {entry.ProcessName}({entry.ProcessId.ToString(CultureInfo.InvariantCulture)}), 일련번호 {entry.ConfigSequence.ToString(CultureInfo.InvariantCulture)}, 규칙 {entry.RuleCount.ToString(CultureInfo.InvariantCulture)}개)");
            KeepControl(entry);
        }
        else
        {
            _calls.TryAdd(entry);
        }
    }

    private void KeepControl(RpcEventEntry entry)
    {
        if (!_control.TryAdd(entry))
        {
            _overflowLog.Error($"RPC 관리 이벤트 버퍼가 가득 차 새 이벤트를 버렸습니다 (상한 {_controlLimit.ToString(CultureInfo.InvariantCulture)}개)");
        }
    }

    private void DropForeign(long lineProcessId, RpcConnectionSink connection, uint connectionProcessId)
    {
        Interlocked.Increment(ref _foreignLineCount);
        if (connection.MismatchWarned)
        {
            return;
        }

        connection.MismatchWarned = true;
        var line = lineProcessId.ToString(CultureInfo.InvariantCulture);
        var owner = connectionProcessId.ToString(CultureInfo.InvariantCulture);
        _foreignLog.Warning($"RPC 이벤트의 ProcessID가 연결한 프로세스와 다릅니다 (줄 {line}, 연결 {owner})");
    }
}
