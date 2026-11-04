using Purplex.Agent.Architecture.Tests.Support;

namespace Purplex.Agent.Architecture.Tests.Products;

public sealed class ProductLocatorTests : IDisposable
{
    private readonly ScratchTree _tree = new();

    // Scenario: HAR-001/S-01 csproj에서 제품 어셈블리 이름을 만든다
    [Fact]
    [Trait("Scenario", "HAR-001/S-01")]
    public void Locate_SourceFoldersWithProjects_ListsAssemblyNamesPreferringAssemblyNameElement()
    {
        _tree.Write("purplex-agent/src/Purplex.Agent.Core/Purplex.Agent.Core.csproj", Project(null));
        _tree.Write("purplex-agent/src/Purplex.Agent.Infrastructure/Purplex.Agent.Infrastructure.csproj", Project(null));
        _tree.Write("purplex-agent/src/Purplex.Agent.Service/Purplex.Agent.Service.csproj", Project("purplex-agent"));
        _tree.Write("purplex-agent/src/notes/README.md", "# notes");
        var start = _tree.Folder("purplex-agent/tests/X/bin/Debug");

        var projects = ProductLocator.Locate(start);

        Assert.Equal(
            ["Purplex.Agent.Core", "Purplex.Agent.Infrastructure", "purplex-agent"],
            projects.Select(p => p.AssemblyName));
        Assert.Equal(
            ["Purplex.Agent.Core", "Purplex.Agent.Infrastructure", "Purplex.Agent.Service"],
            projects.Select(p => p.Folder));
    }

    // Scenario: HAR-001/S-02 폴더는 있는데 불러올 수 없는 어셈블리는 실패한다
    [Fact]
    [Trait("Scenario", "HAR-001/S-02")]
    public void Load_ProjectWithoutTestReference_FailsWithProjectReferenceHint()
    {
        var ghost = new ProductProject("Purplex.Agent.Ghost", "Purplex.Agent.Ghost");

        var error = Assert.Throws<InvalidOperationException>(() => ProductLoader.LoadAll([ghost]));

        Assert.Equal(
            "검사 대상 어셈블리를 불러올 수 없습니다: Purplex.Agent.Ghost (Purplex.Agent.Architecture.Tests에 ProjectReference를 추가하세요)",
            error.Message);
    }

    // Scenario: HAR-001/S-03 대상을 찾지 못하면 아무것도 검사하지 않고 통과하지 않는다
    [Fact]
    [Trait("Scenario", "HAR-001/S-03")]
    public void Locate_NoSourceFolderAbove_FailsNamingStartFolder()
    {
        var start = _tree.Folder("elsewhere/bin");

        var error = Assert.Throws<InvalidOperationException>(() => ProductLocator.Locate(start));

        Assert.Equal($"purplex-agent/src 폴더를 찾지 못했습니다 (시작: {start})", error.Message);
    }

    // Scenario: HAR-001/S-03 대상을 찾지 못하면 아무것도 검사하지 않고 통과하지 않는다
    [Fact]
    [Trait("Scenario", "HAR-001/S-03")]
    public void Locate_SourceFolderWithoutProjects_FailsInsteadOfPassingEmpty()
    {
        _tree.Write("purplex-agent/src/notes/README.md", "# notes");
        _tree.Folder("purplex-agent/src/Purplex.Agent.Core");
        var start = _tree.Folder("purplex-agent/tests/X/bin");

        var error = Assert.Throws<InvalidOperationException>(() => ProductLocator.Locate(start));

        Assert.Equal("검사 대상 어셈블리를 찾지 못했습니다 (purplex-agent/src 아래 csproj 0개)", error.Message);
    }

    public void Dispose() => _tree.Dispose();

    private static string Project(string? assemblyName) =>
        "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n"
        + (assemblyName is null ? "" : $"    <AssemblyName>{assemblyName}</AssemblyName>\n")
        + "  </PropertyGroup>\n</Project>\n";
}
