using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>
/// 주입 시도 포트 대역. 계약: <c>IInjectionAttempt.Run(InjectionRequest(int ProcessId, string DllPath))</c>가 <c>AttemptResult</c>를 돌려준다.
/// <c>AttemptResult.Success</c>, <c>AttemptResult.Failure(string step, int errorCode)</c>, 읽기 속성 <c>Succeeded</c>·<c>Step</c>·<c>ErrorCode</c>.
/// 단계 이름은 BR-40의 글자(모듈 목록 읽기, 대상 열기, 메모리 할당, 경로 쓰기, 함수 주소 얻기, 스레드 만들기, 스레드 대기, 모듈 확인)다.
/// 정해 둔 결과를 차례로 돌려주고 모자라면 마지막 것을 되풀이한다.
/// </summary>
public sealed class FakeInjectionAttempt : IInjectionAttempt
{
    private readonly AttemptResult[] _results;

    public FakeInjectionAttempt(params AttemptResult[] results)
    {
        _results = results.Length == 0 ? [AttemptResult.Success] : results;
    }

    public int Calls { get; private set; }

    /// <summary>값이 있으면 시도할 때 "주입 시도"를 기록한다.</summary>
    public CallOrder? Order { get; set; }

    public static FakeInjectionAttempt FailingAt(params string[] steps) =>
        new(steps.Select(step => AttemptResult.Failure(step, 5)).ToArray());

    public AttemptResult Run(InjectionRequest request)
    {
        Order?.Add("주입 시도");
        return _results[Math.Min(Calls++, _results.Length - 1)];
    }
}
