using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Startup;

internal sealed class RecordingLoadPort : IInjectionPort
{
    private int _moduleReads;

    public string? Failure { get; set; }

    /// <summary>실패하는 단계가 돌려줄 오류 코드. 기본 5.</summary>
    public int ErrorCode { get; set; } = 5;

    /// <summary>true이면 스레드가 끝난 뒤(8단계)의 모듈 목록 읽기만 실패한다. 첫 단계 읽기는 성공한다.</summary>
    public bool FailLaterRead { get; init; }

    public ProtectionRead Protection { get; init; } = ProtectionRead.No;

    public ProtectionRead ReadProtection(int processId) => Protection;

    public bool AlreadyLoaded { get; init; }

    public WaitOutcome Wait { get; init; } = WaitOutcome.Finished;

    public List<string> Calls { get; } = [];

    public List<long> Closed { get; } = [];

    public byte[]? WrittenBytes { get; private set; }

    public long? CreationTime { get; init; } = 1;

    public string LoadedFileName { get; init; } = "PURPLEX-LDAP.DLL";

    public IReadOnlyList<ProcessInfo> ListProcesses() => throw new NotSupportedException();

    public ModuleList ReadModules(int processId)
    {
        Calls.Add(AttemptSteps.ReadModules);
        if (Failure == AttemptSteps.ReadModules || (FailLaterRead && _moduleReads > 0))
        {
            return new ModuleList(null, ErrorCode);
        }

        var loaded = AlreadyLoaded || (++_moduleReads > 1 && Failure != AttemptSteps.CheckModule);
        return new ModuleList(loaded ? [LoadedFileName] : [], 0);
    }

    public PortResult OpenTarget(int processId) => Result(AttemptSteps.OpenTarget, 10);

    public long? ReadCreationTime(long target) => CreationTime;

    public PortResult Allocate(long target, int byteCount) => Result(AttemptSteps.Allocate, 20);

    public int WritePath(long target, long address, byte[] bytes)
    {
        WrittenBytes = bytes;
        return Result(AttemptSteps.WritePath, 0).ErrorCode;
    }

    public PortResult GetLoadLibraryAddress() => Result(AttemptSteps.GetAddress, 40);

    public PortResult CreateThread(long target, long entry, long argument) => Result(AttemptSteps.CreateThread, 30);

    public WaitResult WaitForThread(long thread, TimeSpan timeout)
    {
        Calls.Add(AttemptSteps.WaitThread);
        Assert.Equal(TimeSpan.FromSeconds(30), timeout);
        return new WaitResult(Wait, Wait == WaitOutcome.Failed ? 5 : 0);
    }

    public int Free(long target, long address)
    {
        Calls.Add("메모리 해제");
        return 0;
    }

    public void Close(long handle) => Closed.Add(handle);

    private PortResult Result(string step, long value)
    {
        Calls.Add(step);
        return Failure == step ? new PortResult(0, ErrorCode) : new PortResult(value, 0);
    }
}
