using System.Xml.Linq;

namespace Purplex.Agent.Architecture.Tests.Products;

/// <summary>
/// 테스트 실행 폴더에서 위로 올라가 purplex-agent/src를 찾고 그 아래 프로젝트를 검사 대상으로 삼는다(BR-1~BR-3).
/// csproj만 읽으므로 같은 트리에는 언제나 같은 목록이 나온다(BR-5).
/// </summary>
internal static class ProductLocator
{
    public static IReadOnlyList<ProductProject> Locate(string startFolder)
    {
        var source = FindSourceFolder(startFolder)
            ?? throw new InvalidOperationException($"purplex-agent/src 폴더를 찾지 못했습니다 (시작: {startFolder})");
        var projects = Directory.GetDirectories(source)
            .Select(dir => Path.GetFileName(dir))
            .Order(StringComparer.Ordinal)
            .Select(name => ReadProject(source, name))
            .OfType<ProductProject>()
            .ToList();
        if (projects.Count == 0)
        {
            throw new InvalidOperationException("검사 대상 어셈블리를 찾지 못했습니다 (purplex-agent/src 아래 csproj 0개)");
        }

        return projects;
    }

    private static string? FindSourceFolder(string startFolder)
    {
        for (var dir = new DirectoryInfo(startFolder); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "purplex-agent", "src");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary><c>&lt;폴더&gt;/&lt;폴더&gt;.csproj</c>가 없으면 null. AssemblyName이 없으면 폴더 이름.</summary>
    private static ProductProject? ReadProject(string source, string folder)
    {
        var path = Path.Combine(source, folder, folder + ".csproj");
        if (!File.Exists(path))
        {
            return null;
        }

        var assemblyName = XDocument.Load(path).Descendants()
            .Where(e => e.Name.LocalName == "AssemblyName")
            .Select(e => e.Value.Trim())
            .FirstOrDefault(v => v.Length > 0);
        return new ProductProject(folder, assemblyName ?? folder);
    }
}
