namespace Purplex.Agent.Core.Applying;

/// <summary>보고나 시간 확인을 처리한 결과. Notes는 되돌리지 못한 일처럼 운영자가 알아야 할 사실이다.</summary>
public sealed record ApplyOutcome(ApplyResult Result)
{
    public const string FileNotRestored = "파일을 되돌리지 못함";
    public const string MemoryNotRestored = "공유 메모리를 되돌리지 못함";

    public IReadOnlyList<string> Notes { get; init; } = [];
}
