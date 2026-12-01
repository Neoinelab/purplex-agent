using Purplex.Agent.Architecture.Tests.Inspection;
using Purplex.Agent.Architecture.Tests.Products;

namespace Purplex.Agent.Architecture.Tests.Features;

public sealed class InjectionLayoutTests
{
    [Fact]
    [Trait("Scenario", "LDAP-002/S-04")]
    public void ProductSources_TargetNameOccursOnlyInOperationalComposition()
    {
        var root = FindRoot();
        var files = Directory.EnumerateFiles(Path.Combine(root, "purplex-agent", "src"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(path), "\"lsass(?:\\.exe)?\"", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            .ToArray();

        // 허용 파일: 운영 조립(LdapProtectionWiring)과 HEALTH-001 BR-8의 서비스 확인(HealthServiceChecks) 둘뿐이다.
        var names = files.Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(2, files.Length);
        Assert.Equal(["HealthServiceChecks.cs", "LdapProtectionWiring.cs"], names);
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-70")]
    public void Injection_ReferencesOnlyCoreAndKeepsNativeDeclarationsAtBoundary()
    {
        var products = ProductInspection.Open(AppContext.BaseDirectory);
        var references = Assert.Single(products.References(), product => product.Project.Folder == "Purplex.Agent.Injection").References;

        Assert.Equal(["Purplex.Agent.Core"], references.Where(name => name.StartsWith("Purplex.Agent.", StringComparison.Ordinal)));
        Assert.Empty(NativeDeclarationRule.Check(products.Scope));
        Assert.Empty(DependencyDirectionRule.Check(products.References()));
    }

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "version.props")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("저장소 루트를 찾지 못했습니다");
    }
}
