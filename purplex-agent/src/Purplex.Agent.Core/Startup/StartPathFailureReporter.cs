using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Startup;

/// <summary>시작 경로 오류를 어느 보호의 것으로 남길지: 로그 앞머리, 사유 자리, 사유 앞머리. LDAP과 RPC가 한 보고기를 함께 쓰게 한다.</summary>
public sealed record StartPathFailureProfile(string Label, StatusReasonSlot Slot, string ReasonPrefix)
{
    public static StartPathFailureProfile Ldap { get; } = new("LDAP", StatusReasonSlot.Injection, InjectionReasons.Prefix) { RecordsLsassState = true };

    public static StartPathFailureProfile Rpc { get; } = new("RPC", StatusReasonSlot.RpcRulesNotApplied, RpcReasonTexts.Prefix);

    /// <summary>LSASS 주입 상황 기록에도 적을지. LDAP만 해당한다(PORTAL-004 BR-27의 2a줄).</summary>
    public bool RecordsLsassState { get; init; }

    /// <summary>두 보호가 같은 글자를 쓰도록 예외 종류만 받아 사유 본문을 만든다.</summary>
    public static string ErrorText(string exceptionType) => $"시작 경로 오류 ({exceptionType})";
}

/// <summary>시작 경로의 바깥 경계에서 잡은 예외를 로그와 사유로 남긴다(LDAP-002 BR-58, RPC-004 BR-18). 서비스는 계속 돈다.</summary>
public sealed class StartPathFailureReporter
{
    private readonly PathServices _services;
    private readonly StartPathFailureProfile _profile;

    public StartPathFailureReporter(PathServices services, StartPathFailureProfile profile)
    {
        _services = services;
        _profile = profile;
    }

    public void Report(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var kind = exception.GetType().Name;
        _services.Log.Error($"{_profile.Label} 보호 시작 중 오류가 났습니다: {kind}");
        var text = StartPathFailureProfile.ErrorText(kind);
        // 조회가 상태 사유를 본 뒤에는 항목도 있어야 하므로 기록을 먼저 한다.
        if (_profile.RecordsLsassState)
        {
            _services.Journal?.StartPathFailed(text);
        }

        _services.Reasons.Set(_profile.Slot, _profile.ReasonPrefix + text);
    }
}
