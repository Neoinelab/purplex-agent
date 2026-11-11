using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Probing;

/// <summary>분류된 프로세스 하나.</summary>
public sealed record ClassifiedProcess(ProcessClass Class, RpcProcess Process);

/// <summary>주입 조사 한 번의 결과. 성공이면 분류별 목록(PID 오름차순), 실패면 원인 글자 하나다(BR-5, BR-7).</summary>
public sealed class ScanResult
{
    private readonly Dictionary<ProcessClass, IReadOnlyList<RpcProcess>> _byClass;

    private ScanResult(Dictionary<ProcessClass, IReadOnlyList<RpcProcess>> byClass, string? failureReason)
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
            .ToDictionary(group => group.Key, group => (IReadOnlyList<RpcProcess>)[.. group.Select(item => item.Process).OrderBy(process => process.ProcessId)]);
        return new ScanResult(byClass, null);
    }

    public static ScanResult Failure(string reason) => new([], reason);

    public IReadOnlyList<RpcProcess> Of(ProcessClass kind) => _byClass.GetValueOrDefault(kind, []);

    public int CountOf(ProcessClass kind) => Of(kind).Count;
}
