using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>
/// 내장 필터 처리 결과를 로그(L1~L10)와 상태 사유(R1~R5)로 남긴다(RPC-005 4.4절). 판정은 하지 않고 글자만 만든다.
/// 규칙 이름은 제어 문자와 길이를 다듬어 넣는다(BR-39).
/// </summary>
public sealed class PlatformFilterReporter
{
    private const string NotAppliedPrefix = "RPC platform filters not applied";

    /// <summary>내장 필터가 적용되지 않은 상태인가. 일부 규칙만 만든 경우는 아니다.</summary>
    public static bool NotApplied(StatusReasons reasons)
    {
        ArgumentNullException.ThrowIfNull(reasons);
        return reasons.Get(StatusReasonSlot.PlatformFilters)?.StartsWith(NotAppliedPrefix, StringComparison.Ordinal) == true;
    }

    private const int ListedNames = 5;

    private readonly IAgentLog _log;
    private readonly StatusReasons _reasons;

    public PlatformFilterReporter(IAgentLog log, StatusReasons reasons)
    {
        _log = log;
        _reasons = reasons;
    }

    public void Applied(PlatformFilterPlan plan, string hash)
    {
        foreach (var skipped in plan.Skipped)
        {
            _log.Warning(SkipText(skipped));
        }

        _log.Information(
            $"Windows 내장 RPC 필터를 적용했습니다 (규칙 {plan.RuleCount}개, 판정 필터 {plan.Decisions.Count}개, 기록 필터 {plan.Audits.Count}개, 해시 {hash})");
        if (plan.Skipped.Count == 0)
        {
            _reasons.Clear(StatusReasonSlot.PlatformFilters);
            return;
        }

        _reasons.Set(StatusReasonSlot.PlatformFilters, $"RPC platform filters partially applied: 규칙 {plan.Skipped.Count}개를 만들지 않았습니다 ({NameList(plan.Skipped)})");
    }

    public void ApplyFailed(EngineFailure failure)
    {
        var code = PlatformFilterStepNames.Code(failure.ErrorCode);
        _log.Error($"Windows 내장 RPC 필터를 적용하지 못해 이전 필터를 유지합니다 ({PlatformFilterStepNames.Of(failure.Step)}, 오류 {code})");
        _reasons.Set(StatusReasonSlot.PlatformFilters, $"{NotAppliedPrefix}: Windows 필터 등록에 실패해 이전 필터를 유지합니다 (오류 {code})");
    }

    public void Cleared(string cause, EngineCounts removed)
    {
        _log.Information($"Windows 내장 RPC 필터를 모두 지웠습니다 ({cause}, 판정 필터 {removed.Decision}개, 기록 필터 {removed.Audit}개)");
        _reasons.Clear(StatusReasonSlot.PlatformFilters);
    }

    public void ClearFailed(EngineFailure failure)
    {
        var code = PlatformFilterStepNames.Code(failure.ErrorCode);
        _log.Error($"Windows 내장 RPC 필터를 지우지 못했습니다 ({PlatformFilterStepNames.Of(failure.Step)}, 오류 {code})");
        _reasons.Set(StatusReasonSlot.PlatformFilters, $"{NotAppliedPrefix}: Windows 필터를 지우지 못했습니다 (오류 {code})");
    }

    public void Unreadable(string message)
    {
        _log.Warning($"Windows 내장 RPC 필터 파일을 읽지 못해 이전 필터를 유지합니다: {message}");
        _reasons.Set(StatusReasonSlot.PlatformFilters, $"{NotAppliedPrefix}: 파일을 읽지 못해 이전 필터를 유지합니다");
    }

    public void Invalid(IReadOnlyList<string> errors)
    {
        foreach (var error in errors)
        {
            _log.Warning($"Windows 내장 RPC 필터 파일이 올바르지 않아 이전 필터를 유지합니다: {error}");
        }

        var first = errors.Count > 0 ? errors[0] : string.Empty;
        _reasons.Set(StatusReasonSlot.PlatformFilters, $"{NotAppliedPrefix}: 파일이 올바르지 않아 이전 필터를 유지합니다 ({first})");
    }

    public void AuditPolicy(AuditPolicyReading reading)
    {
        if (!reading.Succeeded)
        {
            _log.Information($"감사 정책 RPC Events를 읽지 못했습니다 (오류 {PlatformFilterStepNames.Code(reading.ErrorCode)})");
        }
        else if (!reading.SuccessEnabled && !reading.FailureEnabled)
        {
            _log.Warning("감사 정책 RPC Events가 꺼져 있어 Windows 내장 RPC 필터의 기록이 보안 로그에 남지 않습니다");
        }
    }

    private static string SkipText(SkippedRule skipped)
    {
        var name = RpcInputText.Tidy(skipped.RuleName);
        return skipped.Reason == SkipReason.Opnum
            ? $"Windows가 opnum 조건을 받지 않아 규칙을 만들지 않았습니다: {name}"
            : $"조건 없는 규칙은 모든 RPC 호출을 막으므로 만들지 않았습니다 (원격 호출만 막으려면 \"protocol\": \"remote\"를 쓰세요): {name}";
    }

    private static string NameList(IReadOnlyList<SkippedRule> skipped)
    {
        var names = string.Join(", ", skipped.Take(ListedNames).Select(rule => RpcInputText.Tidy(rule.RuleName)));
        return skipped.Count > ListedNames ? $"{names} (+{skipped.Count - ListedNames} more)" : names;
    }
}
