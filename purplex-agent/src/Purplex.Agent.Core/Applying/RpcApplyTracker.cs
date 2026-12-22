using System.Globalization;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.RpcInjection;

namespace Purplex.Agent.Core.Applying;

/// <summary>
/// RPC 적용 보고를 판단해 상태 사유를 정한다(RPC-001 3.9절). LDAP 추적기와 달리 규칙을 되돌리지 않는다.
/// RPC DLL은 수십 개 프로세스에 들어가고 SYSTEM이 아닌 서비스도 파이프에 접속하므로, 가짜 거부 한 줄로 차단 규칙이 사라지면 안 되기 때문이다.
/// 여러 스레드(파이프 처리, 쓰기, 주입 조사)가 부르므로 잠금으로 직렬화한다.
/// </summary>
public sealed class RpcApplyTracker : IRpcReportHandler
{
    private readonly object _gate = new();
    private readonly RpcApplyTrackerOptions _options;
    private readonly RpcApplySets _sets = new();
    private readonly IAgentLog _appliedLog;
    private readonly IAgentLog _mismatchLog;
    private readonly IAgentLog _rejectedLog;
    private readonly IAgentLog _sequenceLog;
    private RpcPublishedDocument? _current;
    private string? _writeError;
    private DateTimeOffset _writtenAt;

    // 적용 보고 없음 결과. At은 그 프로세스를 처음 그렇게 본 비교 시각이다.
    private IReadOnlyList<RpcProcessReport> _missing = [];

    public RpcApplyTracker(RpcApplyTrackerOptions options)
    {
        _options = options;
        _appliedLog = LogFor(RpcLogKind.Applied);
        _mismatchLog = LogFor(RpcLogKind.Mismatch);
        _rejectedLog = LogFor(RpcLogKind.Rejected);
        _sequenceLog = LogFor(RpcLogKind.LargeSequence);
    }

    public RpcPublishedDocument? Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public IReadOnlyList<RpcProcess> Applied => Locked(() => _sets.Applied);

    public IReadOnlyList<RpcProcess> Rejected => Locked(() => _sets.Rejected);

    public IReadOnlyList<RpcProcess> Mismatched => Locked(() => _sets.Mismatched);

    public RpcApplySnapshot Snapshot => Locked(() => _sets.Snapshot() with
    {
        Current = _current,
        WrittenAt = _writtenAt,
        Unreported = [.. _missing.Where(item => !_sets.Contains(item.Process))],
    });

    /// <summary>쓰기에 성공한 문서를 현재 문서로 삼는다. 세 집합과 지난 사유가 모두 비워진다(BR-48, BR-58).</summary>
    public void DocumentWritten(RpcPublishedDocument document)
    {
        lock (_gate)
        {
            _current = document;
            _writtenAt = Now();
            _sets.Clear();
            _writeError = null;
            _missing = [];
            ApplyReason();
        }

        _options.HashWatch?.Remember(document.Hash);
        if (_options.Ledger is { } ledger && _options.Clock is { } clock)
        {
            ledger.Record(EventOrigin.Rpc, new PublishedRuleSet(document.RuleCount, document.Version ?? string.Empty, clock.GetUtcNow()));
        }
    }

    /// <summary>쓰기에 실패했다. 현재 문서와 세 집합은 그대로 두고 사유만 켠다.</summary>
    public void WriteFailed(string error)
    {
        _options.Log.Warning($"RPC 규칙 문서를 공유 메모리에 쓰지 못했습니다: {error}");
        lock (_gate)
        {
            _writeError = error;
            ApplyReason();
        }
    }

    /// <summary>쓰기는 성공했지만 알려 둘 일이 있을 때(변경 알림 실패 등)의 경고.</summary>
    public void WriteWarned(string warning) => _options.Log.Warning(warning);

    public void HandleReport(RpcEventEntry entry)
    {
        lock (_gate)
        {
            var process = new RpcProcess(entry.ProcessName, entry.ProcessId);
            switch (entry.Operation)
            {
                case "config_updated":
                    OnUpdated(entry, process);
                    break;
                case "config_rejected":
                    OnRejected(entry, process);
                    break;
                case "protection_removed":
                    _options.Attempts?.Released(new RpcRelease(process, entry.Reason, Now()));
                    _sets.Forget(process.ProcessId);
                    ApplyReason();
                    break;
            }
        }
    }

    /// <summary>주입된 프로세스 중 세 집합 어디에도 없는 것(BR-56). 사유는 바꾸지 않는다.</summary>
    public IReadOnlyList<RpcProcess> FindMissing(IReadOnlyList<RpcProcess> injected)
    {
        lock (_gate)
        {
            return FindMissingLocked(injected);
        }
    }

    /// <summary>적용 보고 없음 결과를 새로 정하고 사유를 다시 정한다.</summary>
    public void UpdateMissing(IReadOnlyList<RpcProcess> injected)
    {
        lock (_gate)
        {
            ReplaceMissing(injected);
        }
    }

    /// <summary>
    /// 현재 문서 일련번호가 기대값과 같을 때만 <see cref="UpdateMissing"/>과 같이 반영한다. 반영했으면 true.
    /// 확인과 반영을 한 잠금 구간에서 해야, 그 사이에 쓰인 새 문서 직후 "적용 보고 없음"이 켜지지 않는다(RPC-002 BR-25, RPC-001 BR-48·BR-58).
    /// </summary>
    public bool UpdateMissingIfCurrent(ulong expectedSequence, IReadOnlyList<RpcProcess> injected)
    {
        lock (_gate)
        {
            if (_current is not { } current || current.Sequence != expectedSequence)
            {
                return false;
            }

            ReplaceMissing(injected);
            return true;
        }
    }

    // 시계가 없는 조립에서는 시각을 쓰는 쪽(조회)도 없다.
    private DateTimeOffset Now() => _options.Clock?.GetUtcNow() ?? default;

    private void ReplaceMissing(IReadOnlyList<RpcProcess> injected)
    {
        var now = Now();
        _missing = [.. FindMissingLocked(injected).Select(process =>
            _missing.FirstOrDefault(known => known.Process == process) ?? new RpcProcessReport(process, string.Empty, now))];
        ApplyReason();
    }

    private IAgentLog LogFor(RpcLogKind kind) => _options.Gate?.For(kind) ?? _options.Log;

    private T Locked<T>(Func<T> read)
    {
        lock (_gate)
        {
            return read();
        }
    }

    private List<RpcProcess> FindMissingLocked(IReadOnlyList<RpcProcess> injected) =>
        [.. injected.Where(process => !_sets.Contains(process)).OrderBy(process => process.ProcessId)];

    private void OnUpdated(RpcEventEntry entry, RpcProcess process)
    {
        if (CurrentFor(entry, process) is not { } current)
        {
            return;
        }

        var same = entry.DocumentHash == current.Hash && entry.RulesetHash == current.Hash && entry.RuleCount == current.RuleCount;
        if (same)
        {
            _sets.MarkApplied(process);
            _appliedLog.Information($"RPC 규칙 문서를 적용했습니다 (일련번호 {Text(current.Sequence)}, 프로세스 {RpcReasonTexts.Describe(process)})");
        }
        else
        {
            _sets.MarkMismatched(new RpcProcessReport(process, string.Empty, Now()));
            _mismatchLog.Warning($"RPC 적용 보고의 해시가 다릅니다 (일련번호 {Text(current.Sequence)}, 프로세스 {RpcReasonTexts.Describe(process)})");
        }

        ApplyReason();
    }

    private void OnRejected(RpcEventEntry entry, RpcProcess process)
    {
        if (CurrentFor(entry, process) is not { } current)
        {
            return;
        }

        _sets.MarkRejected(new RpcProcessReport(process, entry.Reason, Now()));
        _rejectedLog.Warning(
            $"RPC 규칙 문서를 프로세스가 거부했습니다 (일련번호 {Text(current.Sequence)}, 해시 {current.Hash}, 프로세스 {RpcReasonTexts.Describe(process)}): {RpcReasonTexts.Reason(entry.Reason)}");
        ApplyReason();
    }

    // 현재 문서가 없거나 일련번호가 작은 보고는 조용히 무시한다. 큰 보고는 정상 흐름에서 생기지 않으므로 경고를 남긴다(BR-52).
    private RpcPublishedDocument? CurrentFor(RpcEventEntry entry, RpcProcess process)
    {
        if (_current is not { } current)
        {
            _options.Trace?.Write($"RPC 진단: 현재 문서가 없어 보고를 무시했습니다 (프로세스 {RpcReasonTexts.Describe(process)}, 작업 {entry.Operation})");
            return null;
        }

        var reported = Math.Max(entry.ConfigSequence, 0);
        if (reported == (long)current.Sequence)
        {
            return current;
        }

        _options.Trace?.Write(
            $"RPC 진단: 일련번호가 현재 문서와 달라 보고를 무시했습니다 (프로세스 {RpcReasonTexts.Describe(process)}, 작업 {entry.Operation}, 보고 {reported.ToString(CultureInfo.InvariantCulture)}, 현재 {Text(current.Sequence)})");

        if (reported > (long)current.Sequence)
        {
            _sequenceLog.Warning(
                $"RPC 적용 보고의 일련번호가 현재 문서와 맞지 않습니다 (보고 {reported.ToString(CultureInfo.InvariantCulture)}, 현재 {Text(current.Sequence)}, 프로세스 {RpcReasonTexts.Describe(process)})");
        }

        return null;
    }

    // 사유는 한 번에 하나만 켠다. 위 행이 아래 행보다 먼저다(BR-55). 해당하는 행이 없으면 끈다(BR-58).
    // 문서도 쓰기 오류도 없으면 이 추적기가 정한 사유가 없으므로 건드리지 않는다. 시작 때 빈 규칙 실패 사유가 같은 자리에 있을 수 있다(BR-55 2행).
    private void ApplyReason()
    {
        if (_current is null && _writeError is null)
        {
            return;
        }

        var reason = ChooseReason();
        if (reason is null)
        {
            _options.Reasons.Clear(StatusReasonSlot.RpcRulesNotApplied);
        }
        else
        {
            _options.Reasons.Set(StatusReasonSlot.RpcRulesNotApplied, reason);
        }
    }

    private string? ChooseReason()
    {
        if (_writeError is not null)
        {
            return RpcReasonTexts.NotApplied(_writeError);
        }

        if (_current is not { } current)
        {
            return null;
        }

        var rejected = _sets.Rejected;
        if (rejected.Count > 0)
        {
            return RpcReasonTexts.Rejected(current, rejected, _sets.SmallestPidRejectReason ?? string.Empty);
        }

        if (_sets.Mismatched.Count > 0)
        {
            return RpcReasonTexts.Mismatch(current, _sets.Mismatched);
        }

        var missing = FindMissingLocked([.. _missing.Select(item => item.Process)]);
        return missing.Count > 0 ? RpcReasonTexts.NoReport(current, missing) : null;
    }

    private static string Text(ulong value) => value.ToString(CultureInfo.InvariantCulture);
}
