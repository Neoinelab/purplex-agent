namespace Purplex.Agent.Core.Startup;

/// <summary>프로세스 번호와 이미지 경로.</summary>
public sealed record ProcessInfo(int ProcessId, string ImagePath);

/// <summary>모듈 목록 읽기 결과. 읽지 못하면 <see cref="Names"/>가 null이고 오류 코드가 있다.</summary>
public sealed record ModuleList(IReadOnlyList<string>? Names, int ErrorCode);

/// <summary>값 하나를 돌려주는 OS 호출의 결과. <see cref="ErrorCode"/> 0이 성공이다.</summary>
public sealed record PortResult(long Value, int ErrorCode);

/// <summary>스레드 기다림의 결과.</summary>
public enum WaitOutcome
{
    Finished,
    TimedOut,
    Failed,
}

public sealed record WaitResult(WaitOutcome Outcome, int ErrorCode);

/// <summary>후보 프로세스와 모듈 목록을 읽는 일(BR-34의 1, 2).</summary>
public interface IProcessInspector
{
    IReadOnlyList<ProcessInfo> ListProcesses();

    ModuleList ReadModules(int processId);
}

/// <summary>대상을 열고 대상 안의 메모리를 다루는 일(BR-34의 3, 4, 5, 9).</summary>
public interface ITargetMemory
{
    PortResult OpenTarget(int processId);

    PortResult Allocate(long target, int byteCount);

    /// <summary>UTF-16LE, 끝에 NUL인 경로 바이트를 쓴다. 0이 성공이다.</summary>
    int WritePath(long target, long address, byte[] bytes);

    /// <summary>0이 성공이다.</summary>
    int Free(long target, long address);

    void Close(long handle);
}

/// <summary>LoadLibraryW를 원격 스레드로 실행하는 일(BR-34의 6, 7, 8).</summary>
public interface IRemoteLoader
{
    PortResult GetLoadLibraryAddress();

    PortResult CreateThread(long target, long entry, long argument);

    WaitResult WaitForThread(long thread, TimeSpan timeout);
}

/// <summary>
/// 주입에 필요한 OS 일을 하나씩 드러내는 포트(BR-34). 어댑터는 호출과 오류 코드 전달만 하고 판단하지 않는다.
/// 주소와 핸들은 64비트 정수로 주고받는다. 인터페이스 크기 제한(A7) 때문에 역할별 인터페이스를 모은 이름이다.
/// </summary>
public interface IInjectionPort : IProcessInspector, ITargetMemory, IRemoteLoader
{
}
