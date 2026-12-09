using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Probing;

/// <summary>분류된 프로세스 하나. 생성 시각은 같은 PID의 다른 프로세스를 가르는 데만 쓰고 밖으로 내보내지 않는다(PORTAL-004 BR-44).</summary>
public sealed record ClassifiedProcess(ProcessClass Class, RpcProcess Process)
{
    public long? CreationTime { get; init; }
}

/// <summary>주입 조사 한 번의 결과. 성공이면 분류별 목록(PID 오름차순), 실패면 원인 글자 하나다(BR-5, BR-7).</summary>
public sealed class ScanResult
{
    private readonly Dictionary<ProcessClass, IReadOnlyList<ClassifiedProcess>> _byClass;

    private ScanResult(Dictionary<ProcessClass, IReadOnlyList<ClassifiedProcess>> byClass, string? failureReason)
    {
        _byClass = byClass;
        FailureReason = failureReason;
    }

    public bool Succeeded => FailureReason is null;

    public string? FailureReason { get; }

    public static ScanResult Success(IEnumerable<ClassifiedProcess> processes)
    {
        var byClass = processes
            .GroupBy(item => item.Class)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<ClassifiedProcess>)[.. group.OrderBy(item => item.Process.ProcessId)]);
        return new ScanResult(byClass, null);
    }

    public static ScanResult Failure(string reason) => new([], reason);

    public IReadOnlyList<ClassifiedProcess> Classified(ProcessClass kind) => _byClass.GetValueOrDefault(kind, []);

    public IReadOnlyList<RpcProcess> Of(ProcessClass kind) => [.. Classified(kind).Select(item => item.Process)];

    public int CountOf(ProcessClass kind) => Classified(kind).Count;

    /// <summary>원래 주입할 수 없는 세 분류(PORTAL-004 BR-41).</summary>
    public IReadOnlyList<ClassifiedProcess> Uninjectable() =>
        [.. Classified(ProcessClass.Protected), .. Classified(ProcessClass.Wow64), .. Classified(ProcessClass.Unreadable)];
}
