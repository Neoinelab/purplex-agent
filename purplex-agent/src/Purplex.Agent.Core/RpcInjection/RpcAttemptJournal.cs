using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>주입 작업이 시도 기록에 적는 일과 다시 시도 로그(PORTAL-004 BR-50, R1·R2)를 한곳에 둔다.</summary>
internal sealed class RpcAttemptJournal
{
    private readonly RpcAttemptLedger _ledger;
    private readonly IAgentLog _log;

    public RpcAttemptJournal(RpcAttemptLedger ledger, IAgentLog log)
    {
        _ledger = ledger;
        _log = log;
    }

    public RpcAttemptEntry? Find(long processId, long creationTime) => _ledger.Find(processId, creationTime);

    public void Skipped(RpcAttemptEnd skipped) => _ledger.Skipped(skipped);

    public void Starting(RpcProcess process, RpcAttemptEntry? previous)
    {
        if (previous is { Attempts: > 0 })
        {
            _log.Information(
                $"RPC DLL 주입을 다시 시도합니다 ({Describe(process)}, {previous.Attempts + 1}/{RpcAttemptEntry.MaxAttempts}번째)");
        }

        _ledger.Begin(process.ProcessId);
    }

    /// <summary>실패로 3번을 다 썼으면 포기 경고를 남긴다.</summary>
    public void Ended(RpcAttemptEnd end)
    {
        _ledger.Record(end);
        if (end.Result is not { Succeeded: true } && !end.Critical
            && _ledger.Find(end.Process.ProcessId, end.CreationTime) is { } entry)
        {
            ReportExhausted(end.Process, entry);
        }
    }

    /// <summary>3번을 다 쓴 프로세스에 DLL이 없으면 포기 경고를 한 번만 남긴다.</summary>
    public void ReportExhausted(RpcProcess process, RpcAttemptEntry entry)
    {
        if (entry.Attempts >= RpcAttemptEntry.MaxAttempts && _ledger.GiveUp(process.ProcessId))
        {
            _log.Warning(
                $"RPC DLL 주입을 3번 모두 실패해 더 시도하지 않습니다 ({Describe(process)}, {RpcAttemptTexts.GiveUpCause(entry)})");
        }
    }

    private static string Describe(RpcProcess process) => RpcReasonTexts.ProcessList([process]);
}
