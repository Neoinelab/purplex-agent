using System.Globalization;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>
/// RPC 프로세스마다의 미적용 항목(PORTAL-004 BR-37~BR-41). PID마다 위 줄이 먼저다.
/// 보호·32비트·정보를 읽지 못한 프로세스와 적용했다고 보고한 프로세스는 항목이 없다.
/// </summary>
public static class RpcNotAppliedItems
{
    public static IReadOnlyList<NotInjectedItem> Build(RpcNotAppliedFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var probe = facts is { ProbeOff: false, Probe: { Result.Succeeded: true } succeeded } ? succeeded : null;
        var found = new Dictionary<long, NotInjectedItem>();
        var absent = new RpcAbsentDllItems(facts, found);
        List<RpcProcess> installed = [];
        if (probe is null)
        {
            absent.AddRecorded();
        }
        else
        {
            installed = absent.AddMissing(probe);
        }

        AddReported(found, facts.Apply);
        if (probe is not null && facts.Apply.Current is { } current)
        {
            installed.AddRange(probe.Result.Of(ProcessClass.Injected));
            AddUnconfirmed(found, installed, new Unconfirmed(facts.Apply, current.Sequence, probe));
        }

        foreach (var item in probe?.Result.Uninjectable() ?? [])
        {
            found.Remove(item.Process.ProcessId);
        }

        var items = found.Values.ToList();
        if (facts.ChannelNotReadySince is { } since)
        {
            items.Add(Channel(since));
        }

        return [.. items.OrderBy(item => item.ProcessId)];
    }

    // 스스로 보고한 프로세스는 조사에 없어도 담는다.
    private static void AddReported(Dictionary<long, NotInjectedItem> found, RpcApplySnapshot apply)
    {
        if (apply.Current is not { } current)
        {
            return;
        }

        var sequence = current.Sequence.ToString(CultureInfo.InvariantCulture);
        foreach (var report in apply.Rejected)
        {
            var detail = $"DLL이 거부함 (일련번호 {sequence}, 해시 {current.Hash}): {RpcInputText.Tidy(report.Reason)}";
            found.TryAdd(report.Process.ProcessId, Item(report.Process, new Fact(NotAppliedReasons.Rejected, 1, detail), report.At));
        }

        foreach (var report in apply.Mismatched)
        {
            var fact = new Fact(NotAppliedReasons.Fail, 1, $"해시 불일치 (일련번호 {sequence})");
            found.TryAdd(report.Process.ProcessId, Item(report.Process, fact, report.At));
        }
    }

    private static void AddUnconfirmed(Dictionary<long, NotInjectedItem> found, List<RpcProcess> installed, Unconfirmed state)
    {
        var sequence = state.Sequence.ToString(CultureInfo.InvariantCulture);
        foreach (var process in installed.Where(process => !state.Apply.Applied.Any(applied => Same(applied, process))))
        {
            var unreported = state.Apply.Unreported.FirstOrDefault(report => Same(report.Process, process));
            var seen = state.Probe.FirstSeenAt(process.ProcessId);
            var item = unreported is not null
                ? Item(process, new Fact(NotAppliedReasons.NoResponse, 1, $"적용 보고 없음 (일련번호 {sequence})"), unreported.At)
                : Item(
                    process,
                    new Fact(NotAppliedReasons.Waiting, 1, $"적용 보고를 기다립니다 (일련번호 {sequence})"),
                    seen > state.Apply.WrittenAt ? seen : state.Apply.WrittenAt);
            found.TryAdd(process.ProcessId, item);
        }
    }

    internal static bool Same(RpcProcess known, RpcProcess process) =>
        known.ProcessId == process.ProcessId && string.Equals(known.Name, process.Name, StringComparison.OrdinalIgnoreCase);

    internal static NotInjectedItem Item(RpcProcess process, Fact fact, DateTimeOffset occurredAt) => new()
    {
        Protection = "rpc",
        Reason = fact.Reason,
        ProcessId = process.ProcessId,
        ProcessName = RpcInputText.Tidy(process.Name),
        Attempts = fact.Attempts,
        Detail = fact.Detail,
        OccurredAt = occurredAt,
    };

    private static NotInjectedItem Channel(DateTimeOffset since) => new()
    {
        Protection = "rpc",
        Reason = NotAppliedReasons.Waiting,
        Attempts = 0,
        Detail = "규칙 통로가 준비되지 않았습니다",
        OccurredAt = since,
    };

    internal sealed record Fact(string Reason, int Attempts, string Detail);

    private sealed record Unconfirmed(RpcApplySnapshot Apply, ulong Sequence, ProbeSnapshot Probe);
}
