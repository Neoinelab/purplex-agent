using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// 주입 포트 대역(BR-34). 이 단계의 시험은 대상 확인과 모듈 목록만 쓴다. 계약(Core.Startup):
/// <c>IInjectionPort</c>는 <c>IReadOnlyList&lt;ProcessInfo&gt; ListProcesses()</c>, <c>ModuleList ReadModules(int processId)</c>,
/// <c>PortResult OpenTarget(int processId)</c>, <c>PortResult Allocate(long target, int byteCount)</c>,
/// <c>int WritePath(long target, long address, byte[] bytes)</c>(0이 성공), <c>PortResult GetLoadLibraryAddress()</c>,
/// <c>PortResult CreateThread(long target, long entry, long argument)</c>, <c>WaitResult WaitForThread(long thread, TimeSpan timeout)</c>,
/// <c>int Free(long target, long address)</c>, <c>void Close(long handle)</c>를 가진다.
/// <c>ProcessInfo(int ProcessId, string ImagePath)</c>, <c>ModuleList(IReadOnlyList&lt;string&gt;? Names, int ErrorCode)</c>,
/// <c>PortResult(long Value, int ErrorCode)</c>(ErrorCode 0이 성공), <c>WaitResult(WaitOutcome Outcome, int ErrorCode)</c>.
/// </summary>
public sealed class FakeInjectionPort : IInjectionPort
{
    public const string DllFileName = "purplex-ldap.dll";

    private readonly CallOrder _order;

    public FakeInjectionPort(CallOrder order)
    {
        _order = order;
        Processes = [new ProcessInfo(1234, @"C:\TestSystem\lsass.exe")];
    }

    public IReadOnlyList<ProcessInfo> Processes { get; set; }

    /// <summary>대상 프로세스에 DLL이 이미 올라와 있는지.</summary>
    public bool DllLoaded { get; set; }

    /// <summary>LDAP-004: <c>IInjectionPort.ReadProtection(int processId)</c>가 돌려줄 값. 기본은 "아니요"다.</summary>
    public ProtectionRead Protection { get; set; } = ProtectionRead.No;

    public ProtectionRead ReadProtection(int processId) => Protection;

    public IReadOnlyList<ProcessInfo> ListProcesses()
    {
        _order.Add("후보 프로세스 읽기");
        return Processes;
    }

    public ModuleList ReadModules(int processId)
    {
        _order.Add("모듈 목록 읽기");
        return new ModuleList(DllLoaded ? ["ntdll.dll", DllFileName] : ["ntdll.dll"], 0);
    }

    public PortResult OpenTarget(int processId) => throw Unused();

    public long? ReadCreationTime(long target) => throw Unused();

    public PortResult Allocate(long target, int byteCount) => throw Unused();

    public int WritePath(long target, long address, byte[] bytes) => throw Unused();

    public PortResult GetLoadLibraryAddress() => throw Unused();

    public PortResult CreateThread(long target, long entry, long argument) => throw Unused();

    public WaitResult WaitForThread(long thread, TimeSpan timeout) => throw Unused();

    public int Free(long target, long address) => throw Unused();

    public void Close(long handle) => throw Unused();

    private static NotSupportedException Unused() => new("이 시험은 주입 시도 안의 단계를 쓰지 않습니다 (시도는 IInjectionAttempt Fake가 대신합니다)");
}

/// <summary>파일 있음 판정 포트 대역. 계약: <c>IFileProbe.Exists(string path)</c>(Core.Startup). 없다고 정한 경로만 false다.</summary>
public sealed class FakeFileProbe : IFileProbe
{
    public HashSet<string> Missing { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool Exists(string path) => !Missing.Contains(path);
}
