namespace Purplex.Agent.Core.Probing;

/// <summary>마지막 조사 결과와 마친 시각. 상태를 읽는 쪽은 이 값만 읽고 조사를 일으키지 않는다(RPC-002 BR-11).</summary>
public sealed record ProbeSnapshot(ScanResult Result, DateTimeOffset CompletedAt);

/// <summary>조사 캐시. 결과를 통째로 바꿔 넣으므로 읽는 쪽은 잠금 없이 일관된 값을 본다.</summary>
public sealed class InjectionProbeCache
{
    private ProbeSnapshot? _latest;

    public ProbeSnapshot? Latest => Volatile.Read(ref _latest);

    /// <summary>조사가 실패했거나 아직 없으면 null(BR-22).</summary>
    public int? InjectedCount => CountOf(ProcessClass.Injected);

    public int? MissingCount => CountOf(ProcessClass.Missing);

    public void Replace(ScanResult result, DateTimeOffset completedAt) =>
        Volatile.Write(ref _latest, new ProbeSnapshot(result, completedAt));

    private int? CountOf(ProcessClass kind) => Latest is { Result.Succeeded: true } snapshot ? snapshot.Result.CountOf(kind) : null;
}
