namespace Purplex.Agent.Core.Startup;

/// <summary>주입 대상 이미지 경로와 주입할 DLL 경로. 제품 코드에서 lsass 경로는 운영 조립 한 곳에서만 만든다(BR-4).</summary>
public sealed record InjectionPlan(string TargetImagePath, string DllPath);

/// <summary>대상을 확인한 뒤 가는 길.</summary>
public enum RouteKind
{
    NewInjection,
    Reconnect,
    Blocked,
}

/// <summary>경로 고르기 결과. 새 주입이나 재연결이면 <see cref="Request"/>가 있고, 막혔으면 <see cref="Cause"/>에 주입 자리 사유의 원인이 있다.</summary>
public sealed record InjectionRoute(RouteKind Kind, InjectionRequest? Request, string? Cause)
{
    public static InjectionRoute Blocked(string cause) => new(RouteKind.Blocked, null, cause);
}

/// <summary>
/// 대상 프로세스를 정하고 DLL이 이미 있는지 보아 새 주입과 재연결 중 하나를 고른다(BR-31~33).
/// 대상은 이미지 경로가 같은 프로세스가 정확히 하나일 때만 정한다.
/// </summary>
public sealed class InjectionRoutes
{
    private const string RulesLibraryFileName = "purplex-rules.dll";

    private readonly IInjectionPort _port;
    private readonly IFileProbe _files;
    private readonly InjectionPlan _plan;

    public InjectionRoutes(IInjectionPort port, IFileProbe files, InjectionPlan plan)
    {
        _port = port;
        _files = files;
        _plan = plan;
    }

    public InjectionRoute Choose()
    {
        var candidates = _port.ListProcesses()
            .Where(process => string.Equals(process.ImagePath, _plan.TargetImagePath, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (candidates.Count != 1)
        {
            return InjectionRoute.Blocked(InjectionReasons.TargetUnknown(candidates.Count));
        }

        var request = new InjectionRequest(candidates[0].ProcessId, _plan.DllPath);
        if (HasDll(_port.ReadModules(request.ProcessId)))
        {
            return new InjectionRoute(RouteKind.Reconnect, request, null);
        }

        // 파일이 없으면 15초 안에 생길 일이 아니므로 시도를 시작하지 않는다(BR-32). 이미 로드된 DLL은 파일을 다시 쓰지 않아 위에서 먼저 가른다.
        var missing = MissingFile();
        return missing is null
            ? new InjectionRoute(RouteKind.NewInjection, request, null)
            : InjectionRoute.Blocked(InjectionReasons.DllMissing(missing));
    }

    private bool HasDll(ModuleList modules)
    {
        var dllName = Path.GetFileName(_plan.DllPath);
        return modules.Names?.Any(name => string.Equals(name, dllName, StringComparison.OrdinalIgnoreCase)) == true;
    }

    private string? MissingFile()
    {
        var folder = Path.GetDirectoryName(_plan.DllPath) ?? string.Empty;
        return new[] { _plan.DllPath, Path.Combine(folder, RulesLibraryFileName) }.FirstOrDefault(path => !_files.Exists(path));
    }
}
