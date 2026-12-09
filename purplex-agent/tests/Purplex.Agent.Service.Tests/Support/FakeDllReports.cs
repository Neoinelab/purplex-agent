using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>쓴 문서에 DLL이 자동으로 어떻게 답하는지.</summary>
public enum DllReply
{
    /// <summary>연결돼 있지만 보고를 보내지 않는다.</summary>
    Silent,

    /// <summary>같은 네 값의 config_updated를 보낸다.</summary>
    Updated,

    /// <summary>config_rejected를 보낸다.</summary>
    Rejected,

    /// <summary>일련번호는 같고 RulesetHash가 다른 config_updated를 보낸다.</summary>
    Mismatch,
}

/// <summary>
/// 가짜 DLL 보고 공급자(PORTAL-002 BR-66). 실제 호스트의 파이프 관찰자로 LDAP 연결 변화를 알리고, 적용 보고 처리기에 보고를 넣는다.
/// 자동 답은 LDAP 공유 메모리에 문서가 쓰일 때마다 정한 지연(가짜 시계) 뒤에 보낸다. 지연은 가짜 시계로만 흐른다.
/// </summary>
public sealed class FakeDllReports
{
    private readonly Func<IServiceProvider> _host;
    private readonly TimeProvider _clock;
    private DllReply[] _script = [DllReply.Silent];
    private int _writes;

    public FakeDllReports(Func<IServiceProvider> host, TimeProvider clock)
    {
        _host = host;
        _clock = clock;
    }

    /// <summary>모든 쓰기에 같은 답을 한다. <see cref="Script"/>를 덮어쓴다.</summary>
    public DllReply Reply
    {
        get => _script[0];
        set => _script = [value];
    }

    /// <summary>n번째 쓰기가 script의 n번째 답을 받는다. 다 쓰면 마지막 답을 되풀이한다.</summary>
    public void Script(params DllReply[] replies) => _script = replies;

    public TimeSpan Delay { get; set; }

    public string RejectReason { get; set; } = "rejected";

    public bool Connected { get; private set; }

    public void Attach(FakeLdapMemory memory) => memory.Written += OnWritten;

    public void Connect() => SetConnected(true);

    public void Disconnect() => SetConnected(false);

    /// <summary>DLL이 보호 시작을 알린다(protection_added). 연결된 DLL은 이 보고를 이미 보낸 상태다.</summary>
    public void ProtectionAdded() => _host().GetRequiredService<IProtectionEventSink>().OnProtectionAdded();

    /// <summary>적용 대기 중인 문서에 같은 네 값의 config_updated를 보낸다.</summary>
    public void ConfirmPending() => Report(Pending(), "config_updated", null);

    public void ConfirmPendingWithHash(string rulesetHash) => Report(Pending(), "config_updated", rulesetHash);

    public void RejectPending(string reason) => Report(Pending(), "config_rejected", reason);

    /// <summary>RPC 프로세스 하나가 현재 문서를 적용했다고 보고한다.</summary>
    public void RpcUpdated(RpcProcess process) =>
        RpcHandler.HandleReport(RpcEvents.Updated(process, RpcCurrent()));

    public void RpcRejected(RpcProcess process, string reason) =>
        RpcHandler.HandleReport(RpcEvents.Rejected(process, RpcCurrent(), reason));

    private ApplyTracker Tracker => _host().GetRequiredService<ApplyTracker>();

    private IRpcReportHandler RpcHandler => _host().GetRequiredService<IRpcReportHandler>();

    private RpcPublishedDocument RpcCurrent() =>
        _host().GetRequiredService<RpcApplyTracker>().Current ?? throw new InvalidOperationException("현재 RPC 문서가 없습니다");

    private PendingDocument Pending() =>
        Tracker.Pending ?? throw new InvalidOperationException("적용을 기다리는 LDAP 문서가 없습니다");

    private void SetConnected(bool connected)
    {
        Connected = connected;
        _host().GetRequiredService<IPipeServerObserver>().ConnectionChanged(connected);
    }

    private void OnWritten(LdapMemoryWrite write)
    {
        var reply = _script[Math.Min(Interlocked.Increment(ref _writes) - 1, _script.Length - 1)];
        if (reply == DllReply.Silent || !Connected)
        {
            return;
        }

        var delay = Delay;
        _ = Task.Run(async () =>
        {
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, _clock);
            }

            if (!SpinWait.SpinUntil(() => Tracker.Pending?.Sequence == write.Sequence, TimeSpan.FromSeconds(5)))
            {
                return;
            }

            var pending = Tracker.Pending!;
            if (pending.Origin == ApplyOrigin.Rollback)
            {
                return;
            }

            switch (reply)
            {
                case DllReply.Updated:
                    Report(pending, "config_updated", null);
                    break;
                case DllReply.Mismatch:
                    Report(pending, "config_updated", "ffffffffffffffff");
                    break;
                default:
                    Report(pending, "config_rejected", RejectReason);
                    break;
            }
        });
    }

    private void Report(PendingDocument pending, string operation, string? textValue)
    {
        var document = pending.Document;
        var entry = operation == "config_rejected"
            ? new LdapEventEntry { Operation = operation, ConfigSequence = (long)pending.Sequence, DocumentHash = document.DocumentHash, Reason = textValue ?? string.Empty }
            : new LdapEventEntry
            {
                Operation = operation,
                ConfigSequence = (long)pending.Sequence,
                DocumentHash = document.DocumentHash,
                RulesetHash = textValue ?? document.RulesetHash,
                RuleCount = document.RuleCount,
            };
        _host().GetRequiredService<IApplyReportHandler>().HandleReport(entry);
    }
}
