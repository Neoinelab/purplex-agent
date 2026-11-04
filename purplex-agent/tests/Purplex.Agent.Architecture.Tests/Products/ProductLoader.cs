using System.Reflection;

namespace Purplex.Agent.Architecture.Tests.Products;

/// <summary>불러온 제품 어셈블리와 그 프로젝트.</summary>
internal sealed record LoadedProduct(ProductProject Project, Assembly Assembly);

/// <summary>
/// 제품 어셈블리를 이름으로 불러온다. 테스트 프로젝트가 참조하지 않아 불러올 수 없으면 조용히 건너뛰지 않고 실패한다(BR-4).
/// </summary>
internal static class ProductLoader
{
    public static IReadOnlyList<LoadedProduct> LoadAll(IReadOnlyList<ProductProject> projects) =>
        projects.Select(p => new LoadedProduct(p, LoadOne(p.AssemblyName))).ToList();

    private static Assembly LoadOne(string assemblyName)
    {
        try
        {
            return Assembly.Load(new AssemblyName(assemblyName));
        }
        catch (FileNotFoundException error)
        {
            throw new InvalidOperationException(
                $"검사 대상 어셈블리를 불러올 수 없습니다: {assemblyName} (Purplex.Agent.Architecture.Tests에 ProjectReference를 추가하세요)",
                error);
        }
    }
}
