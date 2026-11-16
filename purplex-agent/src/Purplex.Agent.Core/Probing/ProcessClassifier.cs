namespace Purplex.Agent.Core.Probing;

/// <summary>프로세스 정보를 분류표(BR-3)의 위에서부터 처음 맞는 줄로 나눈다. 이름 비교는 대소문자를 무시한다.</summary>
public static class ProcessClassifier
{
    private const string RpcRuntimeDll = "rpcrt4.dll";

    /// <summary>null이면 RPC 프로세스가 아니라 세지 않는다.</summary>
    public static ProcessClass? Classify(ProcessDetail detail, string ourDllName)
    {
        var modules = detail.Modules.Names;
        if (Has(modules, ourDllName))
        {
            return ProcessClass.Injected;
        }

        if (detail.IsProtected == true)
        {
            return ProcessClass.Protected;
        }

        var usesRpc = Has(modules, RpcRuntimeDll);
        if (detail.IsWow64 == true && usesRpc)
        {
            return ProcessClass.Wow64;
        }

        if (detail.CanReceiveRules == false)
        {
            return null;
        }

        if (modules is null || detail.CanReceiveRules is null || detail.IsProtected is null || detail.IsWow64 is null)
        {
            return ProcessClass.Unreadable;
        }

        return usesRpc ? ProcessClass.Missing : null;
    }

    private static bool Has(IReadOnlyList<string>? modules, string name) =>
        modules is not null && modules.Any(module => string.Equals(module, name, StringComparison.OrdinalIgnoreCase));
}
