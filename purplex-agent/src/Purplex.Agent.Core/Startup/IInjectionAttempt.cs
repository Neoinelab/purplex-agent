namespace Purplex.Agent.Core.Startup;

/// <summary>주입 시도 한 번의 입력. 대상은 인자로 받아 RPC 주입에서도 재사용한다(BR-4).</summary>
public sealed record InjectionRequest(int ProcessId, string DllPath);

/// <summary>주입 시도 한 번의 결과. 실패하면 단계 이름(BR-40의 글자)과 오류 코드를 담는다.</summary>
public sealed record AttemptResult
{
    private AttemptResult(bool succeeded, string step, int errorCode)
    {
        Succeeded = succeeded;
        Step = step;
        ErrorCode = errorCode;
    }

    public static AttemptResult Success { get; } = new(true, string.Empty, 0);

    public bool Succeeded { get; }

    public string Step { get; }

    public int ErrorCode { get; }

    public static AttemptResult Failure(string step, int errorCode) => new(false, step, errorCode);
}

/// <summary>주입 시도 한 번을 하는 포트. 시도 안의 단계 순서와 정리는 구현이 BR-35대로 지킨다.</summary>
public interface IInjectionAttempt
{
    AttemptResult Run(InjectionRequest request);
}
