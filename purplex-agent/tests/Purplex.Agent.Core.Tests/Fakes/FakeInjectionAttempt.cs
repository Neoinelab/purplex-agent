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
    private readonly System.Collections.Concurrent.ConcurrentQueue<InjectionRequest> _requests = new();

    public FakeInjectionAttempt(params AttemptResult[] results)
    {
        _results = results.Length == 0 ? [AttemptResult.Success] : results;
    }

    public int Calls { get; private set; }

    public InjectionRequest[] Requests => _requests.ToArray();

    /// <summary>값이 있으면 시도할 때 "주입 시도"를 기록한다.</summary>
    public CallOrder? Order { get; set; }

    /// <summary>
    /// LDAP-004: <c>IInjectionAttempt.ReadProtection(InjectionRequest)</c>가 돌려줄 LSASS 보호 여부. 기본은 "아니요"다.
    /// <c>ProtectionRead</c>(Core.Startup)는 <c>ProtectionRead.No</c>, <c>ProtectionRead.Yes</c>, <c>ProtectionRead.Unknown(int errorCode)</c>를 가진다.
    /// </summary>
    public ProtectionRead Protection { get; set; } = ProtectionRead.No;

    /// <summary>
    /// 단계 이름 목록으로 실패 결과를 만든다. "시도 첫 단계 읽기"는 <c>AttemptResult.FirstReadFailure(5)</c>(확실한 실패),
    /// "8단계 읽기"는 <c>AttemptResult.Failure("모듈 목록 읽기", 5)</c>(결과 모름), 그 밖은 <c>AttemptResult.Failure(단계, 5)</c>다.
    /// </summary>
    public static FakeInjectionAttempt FailingAt(params string[] steps) =>
        new(steps.Select(FailureAt).ToArray());

    public ProtectionRead ReadProtection(InjectionRequest request) => Protection;

    public AttemptResult Run(InjectionRequest request)
    {
        _requests.Enqueue(request);
        Order?.Add("주입 시도");
        return _results[Math.Min(Calls++, _results.Length - 1)];
    }

    private static AttemptResult FailureAt(string step) => step switch
    {
        "시도 첫 단계 읽기" => AttemptResult.FirstReadFailure(5),
        "8단계 읽기" => AttemptResult.Failure(AttemptSteps.ReadModules, 5),
        _ => AttemptResult.Failure(step, 5),
    };
}
