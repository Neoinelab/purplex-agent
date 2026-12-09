using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>
/// DLL이 없는 RPC 프로세스의 시도 기록을 이유·글자로 바꾼다(PORTAL-004 BR-37의 2~7줄).
/// 다시 시도할 일이 없는 설정이면 4줄을 건너뛴다(BR-39).
/// </summary>
internal sealed record RpcMissingVerdict(string Reason, string Detail)
{
    // 대기 함수의 시간 초과 코드(WAIT_TIMEOUT). 어댑터는 시간 초과를 오류 0으로 알리므로 둘 다 시간 초과로 본다.
    private const int WaitTimeoutCode = 258;

    public static RpcMissingVerdict Of(RpcAttemptEntry entry, bool retryAllowed)
    {
        if (entry.SkippedAt is not null && entry.Attempts == 0)
        {
            return new(NotAppliedReasons.Skipped, "크래시 반복 방지 표시 때문에 LSASS를 건너뛰었습니다");
        }

        var retrying = retryAllowed && entry.CanRetry;
        return entry.Last switch
        {
            // 시도 없이 해제 보고만 온 프로세스도 빠진 DLL이다.
            null or { Result.Succeeded: true } => Removed(entry, retrying),
            { Result: { } failed } when retrying =>
                new(NotAppliedReasons.Waiting, Retrying(RpcAttemptTexts.StepAndCode(failed))),
            { Result: { Step: AttemptSteps.WaitThread, ErrorCode: 0 or WaitTimeoutCode } } =>
                new(NotAppliedReasons.TimeOver, "원격 로드 시간 초과 (30초)"),
            { Result: { } failed } => new(NotAppliedReasons.Fail, $"주입 실패 ({RpcAttemptTexts.StepAndCode(failed)})"),
            var thrown => new(NotAppliedReasons.Fail, RpcAttemptTexts.Thrown(thrown?.ExceptionType)),
        };
    }

    // 로드에 성공했는데 DLL이 없다. 해제 보고가 없으면 이유를 알 수 없어 fail이다.
    private static RpcMissingVerdict Removed(RpcAttemptEntry entry, bool retrying)
    {
        var text = RpcAttemptTexts.Released(entry.ReleaseReason);
        if (retrying)
        {
            return new(NotAppliedReasons.Waiting, Retrying(text));
        }

        var reason = entry.ReleaseReason is { } released ? DllReleaseReason.Classify(released) : NotAppliedReasons.Fail;
        return new(reason, text);
    }

    private static string Retrying(string cause) => $"주입을 다시 시도합니다 ({cause})";
}
