using Purplex.Agent.Architecture.Tests.Products;

namespace Purplex.Agent.Architecture.Tests.Inspection;

/// <summary>A1: 에이전트 어셈블리 참조는 Core ← 어댑터 ← Service 방향만 허용한다(BR-13·BR-14).</summary>
internal static class DependencyDirectionRule
{
    public static IReadOnlyList<Violation> Check(IReadOnlyList<ProductReferences> products)
    {
        var agents = new AgentAssemblyNames(products.Select(p => p.Project.AssemblyName));
        var roleByName = products
            .GroupBy(p => p.Project.AssemblyName, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Project.Role, StringComparer.Ordinal);
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var product in products)
        {
            var from = product.Project;
            if (from.Role == ProjectRole.Unknown)
            {
                keys.Add($"{from.AssemblyName}: 의존 방향 표에 없음");
                continue;
            }

            foreach (var target in product.References.Where(agents.Contains))
            {
                var targetRole = roleByName.GetValueOrDefault(target, ProjectRole.Unknown);
                if (!IsAllowed(from.Role, targetRole))
                {
                    keys.Add($"{from.AssemblyName} -> {target}");
                }
            }
        }

        return keys.Select(k => new Violation(k)).ToList();
    }

    private static bool IsAllowed(ProjectRole from, ProjectRole to) => from switch
    {
        ProjectRole.Adapter => to == ProjectRole.Inner,
        ProjectRole.Composition => to is ProjectRole.Inner or ProjectRole.Adapter,
        _ => false,
    };
}
