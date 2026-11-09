using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Rules;

/// <summary>시작 때 쓸 규칙. 빈 규칙마저 후킹 문서로 만들지 못하면 <see cref="Document"/>는 null이다.</summary>
public sealed record StartupRuleSelection(StartupRuleSource Source, string? Reason)
{
    public HookDocument? Document { get; init; }
}
