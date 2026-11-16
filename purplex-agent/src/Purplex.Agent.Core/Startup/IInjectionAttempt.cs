namespace Purplex.Agent.Core.Startup;

/// <summary>주입 시도 한 번의 입력. 대상은 인자로 받아 RPC 주입에서도 재사용한다(BR-4).</summary>
public sealed record InjectionRequest(int ProcessId, string DllPath)
{
    public long? CreationTime { get; init; }
}

/// <summary>주입 시도 한 번의 결과. 실패하면 단계 이름(BR-40의 글자)과 오류 코드를 담는다.</summary>
public sealed record AttemptResult
{
    private AttemptResult(bool succeeded, string step, int errorCode)
    {
        Succeeded = succeeded;
        Step = step;
        ErrorCode = errorCode;
        IsCertainFailure = !succeeded && AttemptSteps.IsCertainFailure(step);
    }

    public static AttemptResult Success { get; } = new(true, string.Empty, 0);

    public bool Succeeded { get; }

    public string Step { get; }

    public int ErrorCode { get; }

    /// <summary>DLL이 대상에 들어가지 않았다고 확신할 수 있는 실패인가(BR-48).</summary>
    public bool IsCertainFailure { get; private init; }

    public static AttemptResult Failure(string step, int errorCode) => new(false, step, errorCode);

    /// <summary>시도 첫 단계의 모듈 목록 읽기 실패. 아직 아무것도 하지 않았으므로 확실한 실패다(LDAP-004 BR-10).</summary>
    public static AttemptResult FirstReadFailure(int errorCode) =>
        new(false, AttemptSteps.ReadModules, errorCode) { IsCertainFailure = true };
}

/// <summary>주입 시도 한 번을 하는 포트. 시도 안의 단계 순서와 정리는 구현이 BR-35대로 지킨다.</summary>
public interface IInjectionAttempt
{
    AttemptResult Run(InjectionRequest request);

    /// <summary>대상이 보호 프로세스인지 읽는다. 표시를 쓰기 전에 주입을 건너뛸지 정하는 데 쓴다(LDAP-004 BR-8).</summary>
    ProtectionRead ReadProtection(InjectionRequest request);
}
