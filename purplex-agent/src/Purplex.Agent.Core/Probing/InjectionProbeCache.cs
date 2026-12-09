namespace Purplex.Agent.Core.Probing;

/// <summary>마지막 조사 결과와 마친 시각. 상태를 읽는 쪽은 이 값만 읽고 조사를 일으키지 않는다(RPC-002 BR-11).</summary>
public sealed record ProbeSnapshot(ScanResult Result, DateTimeOffset CompletedAt)
{
    /// <summary>missing·injected 프로세스의 PID마다, 지금의 분류로 처음 본 조사 시각.</summary>
    public IReadOnlyDictionary<long, DateTimeOffset> FirstSeen { get; init; } = new Dictionary<long, DateTimeOffset>();

    public DateTimeOffset FirstSeenAt(long processId) => FirstSeen.GetValueOrDefault(processId, CompletedAt);
}

/// <summary>조사 캐시. 결과를 통째로 바꿔 넣으므로 읽는 쪽은 잠금 없이 일관된 값을 본다.</summary>
public sealed class InjectionProbeCache
{
    private ProbeSnapshot? _latest;

    public ProbeSnapshot? Latest => Volatile.Read(ref _latest);

    /// <summary>조사가 실패했거나 아직 없으면 null(BR-22).</summary>
    public int? InjectedCount => CountOf(ProcessClass.Injected);

    public int? MissingCount => CountOf(ProcessClass.Missing);

    public void Replace(ScanResult result, DateTimeOffset completedAt)
    {
        var next = new ProbeSnapshot(result, completedAt) { FirstSeen = CarryFirstSeen(Latest, result, completedAt) };
        Volatile.Write(ref _latest, next);
    }

    private static Dictionary<long, DateTimeOffset> CarryFirstSeen(ProbeSnapshot? previous, ScanResult result, DateTimeOffset now)
    {
        var firstSeen = new Dictionary<long, DateTimeOffset>();
        foreach (var kind in new[] { ProcessClass.Missing, ProcessClass.Injected })
        {
            var before = previous?.Result.Classified(kind).ToHashSet() ?? [];
            foreach (var item in result.Classified(kind))
            {
                var processId = item.Process.ProcessId;
                firstSeen[processId] = before.Contains(item) ? previous!.FirstSeenAt(processId) : now;
            }
        }

        return firstSeen;
    }

    private int? CountOf(ProcessClass kind) => Latest is { Result.Succeeded: true } snapshot ? snapshot.Result.CountOf(kind) : null;
}
