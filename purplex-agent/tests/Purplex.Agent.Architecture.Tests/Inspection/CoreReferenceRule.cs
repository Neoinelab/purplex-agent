using Purplex.Agent.Architecture.Tests.Products;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>A2 참조 검사(BR-15): Core는 에이전트 어셈블리(A1이 봄)를 빼면 공유 프레임워크 어셈블리만 참조한다.</summary>
internal static class CoreReferenceRule
{
    public static IReadOnlyList<Violation> Check(ProductReferences core, AgentAssemblyNames agents, IReadOnlySet<string> framework) =>
        core.References
            .Where(name => !agents.Contains(name) && !framework.Contains(name))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(name => new Violation($"{core.Project.AssemblyName} -> {name}"))
            .ToList();
}
