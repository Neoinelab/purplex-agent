using Purplex.Agent.Architecture.Tests.Inspection;

namespace Purplex.Agent.Architecture.Tests.Products;

/// <summary>규칙 ID마다 실제 제품 어셈블리에 쓸 검사기와 범위를 고른다(BR-43).</summary>
internal static class ProductRuleCatalog
{
    public static IReadOnlyList<Violation> Check(string ruleId, ProductInspection products) => ruleId switch
    {
        "A1" => DependencyDirectionRule.Check(products.References()),
        "A2" => CheckCoreIo(products),
        "A3" => ServiceLocatorRule.Check(products.Scope, products.Root),
        "A4" => MutableStaticRule.Check(products.Scope),
        "A5" => NativeDeclarationRule.Check(products.Scope),
        "A6" => RecordMutabilityRule.Check(products.Scope),
        "A7" => InterfaceSizeRule.Check(products.Scope),
        "A8" => CallbackMutabilityRule.Check(products.Scope),
        "A9" => InterfaceDefaultRule.Check(products.Scope),
        "A10" => HollowBodyRule.Check(products.Scope),
        "A11" => CollaboratorBundleRule.Check(products.Scope),
        "A12" => TwinTypeRule.Check(products.Scope),
        _ => throw new ArgumentOutOfRangeException(nameof(ruleId), ruleId, "알 수 없는 규칙 ID"),
    };

    private static List<Violation> CheckCoreIo(ProductInspection products)
    {
        var references = products.References();
        var agents = new AgentAssemblyNames(references.Select(r => r.Project.AssemblyName));
        var fromReferences = references
            .Where(r => r.Project.Role == ProjectRole.Inner)
            .SelectMany(core => CoreReferenceRule.Check(core, agents, FrameworkAssemblies.AssemblyNames));
        return fromReferences.Concat(CoreIoUsageRule.Check(products.CoreScope))
            .OrderBy(v => v.Key, StringComparer.Ordinal)
            .ToList();
    }
}
