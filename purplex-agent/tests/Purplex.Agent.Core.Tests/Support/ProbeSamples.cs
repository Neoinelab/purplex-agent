using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>주입 조사 시험용 프로세스 정보와 조사 결과 표본(RPC-002). Service.Tests도 링크해서 쓴다.</summary>
internal static class ProbeSamples
{
    public const string SelfPath = @"C:\Program Files\PurpleXAgent\purplex-agent.exe";
    public const string HookPath = @"C:\Program Files\PurpleXAgent\purplex-rpc.dll";
    public const int SelfPid = 500;

    public static ProcessDetail Readable(params string[] modules) => new()
    {
        ImagePath = @"C:\Windows\System32\svc.exe",
        IsProtected = false,
        IsWow64 = false,
        CanReceiveRules = true,
        CreationTime = 1,
        Modules = new ModuleList(modules, 0),
    };

    public static ProcessDetail Missing() => Readable("ntdll.dll", "rpcrt4.dll");

    public static ProcessDetail Injected() => Readable("ntdll.dll", "rpcrt4.dll", "purplex-rpc.dll");

    public static ProcessDetail Unreadable() => Readable() with { Modules = new ModuleList(null, 5) };

    public static ProcessDetail Protected() => Unreadable() with { IsProtected = true };

    public static ProcessDetail Wow64() => Missing() with { IsWow64 = true };

    public static ClassifiedProcess Item(ProcessClass kind, long pid, string name) => new(kind, new RpcProcess(name, pid));

    public static ScanResult Success(params ClassifiedProcess[] items) => ScanResult.Success(items);

    public static ScanResult MissingScan(params (long Pid, string Name)[] processes) =>
        ScanResult.Success(processes.Select(p => Item(ProcessClass.Missing, p.Pid, p.Name)));

    public static ScanResult InjectedScan(params (long Pid, string Name)[] processes) =>
        ScanResult.Success(processes.Select(p => Item(ProcessClass.Injected, p.Pid, p.Name)));

    public static ScanResult Nothing() => ScanResult.Success([]);

    /// <summary>분류마다 PID를 겹치지 않게 매긴 processes를 만든다.</summary>
    public static ScanResult WithCounts(int injected, int missing, int others)
    {
        var items = new List<ClassifiedProcess>();
        items.AddRange(Many(ProcessClass.Injected, injected, 1000));
        items.AddRange(Many(ProcessClass.Missing, missing, 2000));
        items.AddRange(Many(ProcessClass.Protected, others, 3000));
        items.AddRange(Many(ProcessClass.Wow64, others, 4000));
        items.AddRange(Many(ProcessClass.Unreadable, others, 5000));
        return ScanResult.Success(items);
    }

    private static IEnumerable<ClassifiedProcess> Many(ProcessClass kind, int count, int firstPid) =>
        Enumerable.Range(0, count).Select(index => Item(kind, firstPid + index, $"p{firstPid + index}.exe"));
}
