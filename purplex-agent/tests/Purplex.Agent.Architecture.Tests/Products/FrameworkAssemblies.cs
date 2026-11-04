namespace Purplex.Agent.Architecture.Tests.Products;

/// <summary>
/// 공유 프레임워크 어셈블리 이름(BR-15): 테스트를 실행하는 런타임 폴더(Microsoft.NETCore.App)에 dll이 있는 것.
/// 목록을 하드코딩하지 않아 런타임 패치 버전이 바뀌어도 그대로 맞는다.
/// </summary>
internal static class FrameworkAssemblies
{
    public static IReadOnlySet<string> AssemblyNames { get; } = ReadNames();

    private static HashSet<string> ReadNames()
    {
        var folder = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        return Directory.GetFiles(folder, "*.dll")
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
