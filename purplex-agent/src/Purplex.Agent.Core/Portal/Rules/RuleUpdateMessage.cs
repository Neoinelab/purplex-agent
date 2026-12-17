using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>
/// 조회 응답의 message(PORTAL-002 BR-48). 규칙이 적용됐으면 빈 글자이고, 아니면 "waiting: " 또는 "error: "로 시작한다.
/// 새 문서를 쓰는 중이면 앞선 실패 사유보다 대기가 먼저다.
/// </summary>
internal static class RuleUpdateMessage
{
    private const string NoReportYet = "DLL의 적용 보고를 기다립니다";

    public static string Of(RulePullInput input, bool updated)
    {
        if (updated)
        {
            return string.Empty;
        }

        if (input.UserSidFailure is { } sidFailure) { return Error(sidFailure); }

        if (input.FilterFailure is { } filter)
        {
            return Error(filter);
        }

        if (input.NotInjected.FirstOrDefault(item => item.Reason != NotAppliedReasons.Waiting) is { } failed)
        {
            return Error(failed.Detail);
        }

        if (input.NotInjected.Count > 0)
        {
            return Waiting(input.NotInjected[0].Detail);
        }

        return input.ApplyFailure is { } apply ? Error(apply) : Waiting(NoReportYet);
    }

    private static string Error(string detail) => $"error: {detail}";

    private static string Waiting(string detail) => $"waiting: {detail}";
}
