using System.Globalization;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>
/// LSASS의 미적용 항목을 많아야 하나 만든다(PORTAL-004 BR-26~BR-28).
/// DLL이 없는 이유(주입 상황)가 규칙 적용 상황보다 근본이라 먼저 본다.
/// </summary>
public static class LsassNotAppliedItems
{
    public static IReadOnlyList<NotInjectedItem> Build(LsassInjectionSnapshot injection, LdapApplySnapshot apply)
    {
        ArgumentNullException.ThrowIfNull(injection);
        ArgumentNullException.ThrowIfNull(apply);
        var item = StartPathError(injection, apply) ?? Absent(injection) ?? Waiting(injection, apply) ?? Failed(apply.LastFailure);
        return item is null ? [] : [item];
    }

    // 주입하지 않기로 정한 원인(1·2줄)은 그보다 앞선다. DLL이 연결돼 있으면 시작 경로 오류는 DLL이 없다는 뜻이 아니다.
    private static NotInjectedItem? StartPathError(LsassInjectionSnapshot injection, LdapApplySnapshot apply) =>
        injection.StartFailure is { } failure && injection.Phase != LsassInjectionPhase.Skipped && !apply.Connected
            ? Item(injection.ProcessId, new Situation(NotAppliedReasons.Fail, injection.Attempts, failure.Detail), failure.At)
            : null;

    private static NotInjectedItem? Absent(LsassInjectionSnapshot injection)
    {
        // 시작 경로가 끝났으면 더는 주입하는 중이 아니다.
        var phase = injection is { StartFailure: not null, Phase: LsassInjectionPhase.Injecting } ? LsassInjectionPhase.None : injection.Phase;
        var (reason, attempts, detail) = phase switch
        {
            LsassInjectionPhase.Skipped => (NotAppliedReasons.Skipped, 0, injection.Cause),
            LsassInjectionPhase.Injecting => (NotAppliedReasons.Waiting, injection.Attempts, "LSASS에 DLL을 주입하는 중입니다"),
            LsassInjectionPhase.Failed => (NotAppliedReasons.Fail, injection.Attempts, injection.Cause),
            LsassInjectionPhase.ReportTimedOut => (NotAppliedReasons.TimeOver, injection.Attempts, injection.Cause),
            LsassInjectionPhase.Released => (
                DllReleaseReason.Classify(injection.Cause),
                injection.Attempts,
                InjectionReasons.Released(RpcInputText.Tidy(injection.Cause))),
            _ => (string.Empty, 0, string.Empty),
        };
        return reason.Length == 0 ? null : Item(injection.ProcessId, new Situation(reason, attempts, detail), injection.Since);
    }

    private static NotInjectedItem? Waiting(LsassInjectionSnapshot injection, LdapApplySnapshot apply)
    {
        // 되돌리는 동안에는 새 규칙이 왜 적용되지 않았는지가 보여야 한다.
        if (apply.InProgress is not { } update || (update.IsRollback && apply.LastFailure is not null))
        {
            return null;
        }

        var what = apply.Connected ? "적용 보고를" : "이벤트 파이프 연결을";
        var detail = string.Create(CultureInfo.InvariantCulture, $"LDAP DLL의 {what} 기다립니다 (일련번호 {update.LastSequence})");
        return Item(injection.ProcessId, new Situation(NotAppliedReasons.Waiting, update.Writes, detail), update.StartedAt);
    }

    // 저장한 기록은 기록할 때의 PID를 그대로 쓴다.
    private static NotInjectedItem? Failed(NotAppliedRecord? failure) =>
        failure is null
            ? null
            : Item(failure.ProcessId, new Situation(failure.Reason, failure.Attempts, failure.Detail), failure.OccurredAt);

    private static NotInjectedItem Item(long? processId, Situation situation, DateTimeOffset occurredAt) => new()
    {
        Protection = "ldap",
        Reason = situation.Reason,
        ProcessId = processId,
        ProcessName = HealthServiceChecks.LsassImage,
        Attempts = situation.Attempts,
        Detail = situation.Detail,
        OccurredAt = occurredAt,
    };

    private sealed record Situation(string Reason, int Attempts, string Detail);
}
