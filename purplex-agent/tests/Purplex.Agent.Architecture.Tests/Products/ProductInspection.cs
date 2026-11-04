using Purplex.Agent.Architecture.Tests.Inspection;

namespace Purplex.Agent.Architecture.Tests.Products;

/// <summary>실제 검사의 입력: 찾아서 불러온 제품 어셈블리, 그 전체 타입 범위, Core 범위, 컴포지션 루트.</summary>
internal sealed class ProductInspection
{
    private const string BootstrapNamespace = "Purplex.Agent.Service.Bootstrap";

    private ProductInspection(IReadOnlyList<LoadedProduct> products)
    {
        Products = products;
        Scope = InspectionScope.Of(products.SelectMany(p => p.Assembly.GetTypes()));
        var core = products.Where(p => p.Project.Role == ProjectRole.Inner).ToList();
        CoreScope = InspectionScope.Of(core.SelectMany(p => p.Assembly.GetTypes()));
        var service = products.FirstOrDefault(p => p.Project.Role == ProjectRole.Composition);
        Root = service is null ? null : new CompositionRoot(service.Assembly, BootstrapNamespace);
    }

    public IReadOnlyList<LoadedProduct> Products { get; }

    public InspectionScope Scope { get; }

    public InspectionScope CoreScope { get; }

    /// <summary>Service 프로젝트가 없으면 null(A3 예외 없음).</summary>
    public CompositionRoot? Root { get; }

    public static ProductInspection Open(string startFolder) =>
        new(ProductLoader.LoadAll(ProductLocator.Locate(startFolder)));

    public IReadOnlyList<ProductReferences> References() =>
        Products
            .Select(p => new ProductReferences(p.Project, p.Assembly.GetReferencedAssemblies().Select(n => n.Name ?? "").ToList()))
            .ToList();
}
