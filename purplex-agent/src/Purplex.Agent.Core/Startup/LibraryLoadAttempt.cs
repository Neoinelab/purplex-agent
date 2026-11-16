using System.Text;

namespace Purplex.Agent.Core.Startup;

/// <summary>주입 한 번의 순서와 자원 정리 판단. OS 호출은 포트가 맡는다(LDAP-002 BR-35~39).</summary>
public sealed class LibraryLoadAttempt : IInjectionAttempt
{
    private readonly IInjectionPort _port;

    public LibraryLoadAttempt(IInjectionPort port)
    {
        _port = port;
    }

    public ProtectionRead ReadProtection(InjectionRequest request) => _port.ReadProtection(request.ProcessId);

    public AttemptResult Run(InjectionRequest request)
    {
        var modules = _port.ReadModules(request.ProcessId);
        if (modules.Names is null)
        {
            return AttemptResult.FirstReadFailure(modules.ErrorCode);
        }

        if (ContainsDll(modules, request.DllPath))
        {
            return AttemptResult.Success;
        }

        var target = _port.OpenTarget(request.ProcessId);
        if (target.Value == 0)
        {
            return AttemptResult.Failure(AttemptSteps.OpenTarget, target.ErrorCode);
        }

        try
        {
            if (request.CreationTime is { } expected && _port.ReadCreationTime(target.Value) != expected)
            {
                return AttemptResult.Failure(AttemptSteps.CheckIdentity, 0);
            }

            return Load(target.Value, request);
        }
        finally
        {
            _port.Close(target.Value);
        }
    }

    private static bool ContainsDll(ModuleList modules, string path) =>
        modules.Names?.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase) == true;

    private AttemptResult Load(long target, InjectionRequest request)
    {
        var bytes = Encoding.Unicode.GetBytes(request.DllPath + '\0');
        var memory = _port.Allocate(target, bytes.Length);
        if (memory.Value == 0)
        {
            return AttemptResult.Failure(AttemptSteps.Allocate, memory.ErrorCode);
        }

        var allocation = new RemoteAllocation(target, memory.Value);
        try
        {
            var written = _port.WritePath(target, memory.Value, bytes);
            return written == 0
                ? StartLoader(allocation, request)
                : AttemptResult.Failure(AttemptSteps.WritePath, written);
        }
        finally
        {
            // 스레드가 아직 경로를 읽을 수 있으면 원격 메모리를 남긴다(BR-37).
            if (allocation.MayRelease)
            {
                _port.Free(target, memory.Value);
            }
        }
    }

    private AttemptResult StartLoader(RemoteAllocation allocation, InjectionRequest request)
    {
        var address = _port.GetLoadLibraryAddress();
        if (address.Value == 0)
        {
            return AttemptResult.Failure(AttemptSteps.GetAddress, address.ErrorCode);
        }

        // OS가 스레드를 만든 뒤 어댑터에서 예외가 나도 원격 경로는 해제하지 않는다.
        allocation.MayRelease = false;
        var thread = _port.CreateThread(allocation.Target, address.Value, allocation.Address);
        if (thread.Value == 0)
        {
            allocation.MayRelease = true;
            return AttemptResult.Failure(AttemptSteps.CreateThread, thread.ErrorCode);
        }

        try
        {
            var wait = _port.WaitForThread(thread.Value, TimeSpan.FromSeconds(30));
            if (wait.Outcome != WaitOutcome.Finished)
            {
                return AttemptResult.Failure(AttemptSteps.WaitThread, wait.ErrorCode);
            }

            allocation.MayRelease = true;
            var modules = _port.ReadModules(request.ProcessId);
            return modules.Names is null
                ? AttemptResult.Failure(AttemptSteps.ReadModules, modules.ErrorCode)
                : ContainsDll(modules, request.DllPath) ? AttemptResult.Success : AttemptResult.Failure(AttemptSteps.CheckModule, 0);
        }
        finally
        {
            _port.Close(thread.Value);
        }
    }

    private sealed class RemoteAllocation(long target, long address)
    {
        public long Target { get; } = target;

        public long Address { get; } = address;

        public bool MayRelease { get; set; } = true;
    }
}
