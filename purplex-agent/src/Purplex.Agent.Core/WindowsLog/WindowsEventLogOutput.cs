using System.Collections.Immutable;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.WindowsLog;

/// <summary>
/// 경고 이상의 운영 로그와 LDAP 차단 이벤트를 Windows 이벤트 로그에 쓴다(PIPE-001 BR-57~BR-68).
/// 넣는 쪽은 대기열(1024)에 넣기만 하고 RunAsync가 배경에서 쓴다. 처리 단계와 로그를 남기는 쪽이 쓰기를 기다리지 않게 하려는 것이다.
/// </summary>
public sealed class WindowsEventLogOutput : IEventLogSink, IDisposable
{
    public const string SourceName = "PurplexAgent";

    private const int Capacity = 1024;
    private const int BlockedPerSecond = 100;
    private const int MaxMessageLength = 31_000;
    private const string CutMark = "…(잘림)";

    // 이 글자로 시작하는 경고는 복사하지 않는다. 쓰기 실패 경고가 다시 쓰기를 부르는 되풀이를 막는다(BR-68).
    private static readonly ImmutableArray<string> OwnWarnings =
    [
        $"Windows 이벤트 로그 원본 {SourceName}를 등록하지 못해",
        "Windows 이벤트 로그에 쓰지 못했습니다",
        "Windows 이벤트 로그에 쓸 항목이 많아",
    ];

    private readonly object _gate = new();
    private readonly EventLogOutputOptions _options;
    private readonly ILogLevelControl _level;
    private readonly EventLogOutputPorts _ports;
    private readonly LossNotice _dropped;
    private readonly Queue<EventLogEntry> _entries = new();
    private TaskCompletionSource? _arrival;
    // null은 원본 확인 전, true는 쓸 수 있음, false는 이번 실행에서 쓰지 않음이다.
    private bool? _sourceReady;
    private DateTimeOffset _windowStart = DateTimeOffset.MinValue;
    private int _windowCount;
    private string? _lastFailure;

    public WindowsEventLogOutput(EventLogOutputOptions options, ILogLevelControl level, EventLogOutputPorts ports)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(ports);
        _options = options;
        _level = level;
        _ports = ports;
        _sourceReady = options.Enabled ? null : false;
        _dropped = new LossNotice(ports.Clock, (count, _) => ports.Log.Warning($"Windows 이벤트 로그에 쓸 항목이 많아 {count}개를 버렸습니다"));
    }

    public int QueuedCount
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    /// <summary>원본을 확인하고 없으면 등록한다(BR-60). 꺼져 있으면 아무것도 하지 않는다.</summary>
    public void Start()
    {
        if (!_options.Enabled)
        {
            return;
        }

        try
        {
            if (!_ports.Target.SourceExists(SourceName))
            {
                _ports.Target.CreateSource(SourceName);
            }

            lock (_gate)
            {
                _sourceReady = true;
                SignalArrivalLocked();
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // 확인 전에 보관한 항목은 쓸 곳이 없어 비운다. 넘쳐서 버린 것이 아니므로 L517에 세지 않는다(BR-81).
            lock (_gate)
            {
                _sourceReady = false;
                _entries.Clear();
            }

            _ports.Log.Warning($"{OwnWarnings[0]} 이번 실행에서는 Windows 이벤트 로그에 쓰지 않습니다: {exception.GetType().Name}");
        }
    }

    /// <summary>주 로그에 실제로 남는 경고·오류·심각 로그만 넣는다(BR-61). 수준은 포털이 실행 중에 바꾸므로 매번 지금 값을 읽는다.</summary>
    public void OnLog(LogSeverity severity, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var entry = severity switch
        {
            LogSeverity.Warning when _level.Current <= AgentLogLevel.Warning => new EventLogEntry(EventLogEntryKind.Warning, 1001, Cut(message)),
            LogSeverity.Error => new EventLogEntry(EventLogEntryKind.Error, 1002, Cut(message)),
            LogSeverity.Critical => new EventLogEntry(EventLogEntryKind.Error, 1003, Cut(message)),
            _ => null,
        };
        if (entry is not null && !OwnWarnings.Any(prefix => message.StartsWith(prefix, StringComparison.Ordinal)))
        {
            Add(entry, rateLimited: false);
        }
    }

    /// <summary>LDAP 일반 이벤트 중 차단만 넣는다. 초당 100개까지다(BR-61·BR-66).</summary>
    public void OnLdapEvent(NormalizedEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Origin != EventOrigin.Ldap || item.Verdict != "block" || EventOperations.IsManagement(item.Source.Operation))
        {
            return;
        }

        Add(new EventLogEntry(EventLogEntryKind.Warning, 2001, Cut(RecentEventLine.Of(item))), rateLimited: true);
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            Task wait;
            EventLogEntry? next;
            lock (_gate)
            {
                next = null;
                if (_sourceReady == true)
                {
                    _entries.TryDequeue(out next);
                }

                _arrival = next is null ? new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) : null;
                wait = _arrival?.Task ?? Task.CompletedTask;
            }

            if (next is null)
            {
                await wait.WaitAsync(cancellationToken).ConfigureAwait(false);
                continue;
            }

            WriteOne(next);
        }
    }

    public void Dispose() => _dropped.Dispose();

    private static string Cut(string message) => message.Length <= MaxMessageLength ? message : message[..MaxMessageLength] + CutMark;

    private void Add(EventLogEntry entry, bool rateLimited)
    {
        lock (_gate)
        {
            // 원본 확인 전에도 받아 둔다. 시작 직후 경고(L518 등)가 운영자에게 가장 필요한 항목이기 때문이다(BR-81).
            if (_sourceReady == false)
            {
                return;
            }

            if ((rateLimited && !TakeBlockedSlotLocked()) || _entries.Count >= Capacity)
            {
                _dropped.Add(1);
                return;
            }

            _entries.Enqueue(entry);
            SignalArrivalLocked();
        }
    }

    private void SignalArrivalLocked()
    {
        _arrival?.TrySetResult();
        _arrival = null;
    }

    // 차단 공격이 몰릴 때 Application 로그가 다른 프로그램의 기록을 밀어내지 않게 한다(BR-66).
    private bool TakeBlockedSlotLocked()
    {
        var now = _ports.Clock.GetUtcNow();
        if (now - _windowStart >= TimeSpan.FromSeconds(1))
        {
            (_windowStart, _windowCount) = (now, 0);
        }

        if (_windowCount >= BlockedPerSecond)
        {
            return false;
        }

        _windowCount++;
        return true;
    }

    private void WriteOne(EventLogEntry entry)
    {
        try
        {
            _ports.Target.Write(SourceName, entry);
            _lastFailure = null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // 원인 글자가 바뀔 때만 남긴다. 쓰기가 계속 실패하는 동안 경고가 쌓이지 않게 한다(BR-68).
            var cause = exception.GetType().Name;
            if (cause != _lastFailure)
            {
                _lastFailure = cause;
                _ports.Log.Warning($"Windows 이벤트 로그에 쓰지 못했습니다: {cause}");
            }
        }
    }
}
