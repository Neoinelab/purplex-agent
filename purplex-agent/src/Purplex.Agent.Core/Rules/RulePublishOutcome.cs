namespace Purplex.Agent.Core.Rules;

public sealed record RulePublishOutcome(bool Applied, IReadOnlyList<string> Errors)
{
    /// <summary>실패 이유를 게시한 쪽이 이미 로그로 남겼다. 같은 경고가 두 번 남지 않게 호출자가 건너뛴다.</summary>
    public bool Logged { get; init; }
}
