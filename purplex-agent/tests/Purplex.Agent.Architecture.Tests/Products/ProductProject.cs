namespace Purplex.Agent.Architecture.Tests.Products;

/// <summary>프로젝트 역할(HAR-001 2절). 폴더 이름으로만 정한다.</summary>
internal enum ProjectRole
{
    Unknown,
    Inner,
    Adapter,
    Composition,
}

/// <summary>purplex-agent/src 아래 프로젝트 하나. 역할은 폴더 이름, 비교는 어셈블리 이름으로 한다.</summary>
internal sealed record ProductProject(string Folder, string AssemblyName)
{
    public ProjectRole Role => Folder switch
    {
        "Purplex.Agent.Core" => ProjectRole.Inner,
        "Purplex.Agent.Infrastructure" or "Purplex.Agent.Communication" or "Purplex.Agent.Injection" => ProjectRole.Adapter,
        "Purplex.Agent.Service" => ProjectRole.Composition,
        _ => ProjectRole.Unknown,
    };
}

/// <summary>제품 어셈블리 하나와 그것이 참조하는 어셈블리 이름(A1·A2 참조 검사의 입력, BR-45).</summary>
internal sealed record ProductReferences(ProductProject Project, IReadOnlyList<string> References);

/// <summary>에이전트 어셈블리 판정(BR-13): 제품 어셈블리 이름, <c>Purplex.Agent.</c> 접두, <c>purplex-agent</c>.</summary>
internal sealed class AgentAssemblyNames
{
    private readonly HashSet<string> _products;

    public AgentAssemblyNames(IEnumerable<string> productNames)
    {
        _products = new HashSet<string>(productNames, StringComparer.Ordinal);
    }

    public bool Contains(string name) =>
        _products.Contains(name)
        || name.StartsWith("Purplex.Agent.", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "purplex-agent", StringComparison.OrdinalIgnoreCase);
}
