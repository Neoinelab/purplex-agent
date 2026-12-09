using System.Globalization;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>시도 결과를 로그와 미적용 항목에 적는 글자(PORTAL-004 3.7절, 4.5절). 예외 메시지는 넣지 않는다.</summary>
internal static class RpcAttemptTexts
{
    public static string StepAndCode(AttemptResult result) =>
        string.Create(CultureInfo.InvariantCulture, $"단계 {result.Step}, 오류 {result.ErrorCode}");

    public static string Released(string? reason) =>
        reason is null ? "DLL이 사라졌습니다" : InjectionReasons.Released(RpcInputText.Tidy(reason));

    public static string Thrown(string? exceptionType) => $"주입 중 예외 ({exceptionType})";

    /// <summary>3번을 쓰고 포기할 때의 원인 자리.</summary>
    public static string GiveUpCause(RpcAttemptEntry entry) => entry.Last switch
    {
        { Result: { Succeeded: false } failed } => StepAndCode(failed),
        { Result.Succeeded: true } => Released(entry.ReleaseReason),
        var thrown => Thrown(thrown?.ExceptionType),
    };
}
