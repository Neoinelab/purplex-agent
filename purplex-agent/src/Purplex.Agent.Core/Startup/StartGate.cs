using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Startup;

/// <summary>
/// 개발 PC에서 실수로 주입이 일어나지 않게 하는 안전 잠금(BR-1). 표의 위 조건부터 보고 처음 거짓인 조건의 로그만 돌려준다.
/// 순수 판단이라 파일과 전역 객체를 건드리지 않는다.
/// </summary>
public sealed class StartGate
{
    /// <summary>시작을 허락하는 유일한 계정.</summary>
    public string RequiredAccount { get; } = "SYSTEM";

    public StartDecision Decide(StartInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (!inputs.IsService)
        {
            return Refuse("서비스로 실행되지 않아 LDAP 보호를 시작하지 않습니다", null);
        }

        if (inputs.Mode is not (ProtectionMode.Ldap or ProtectionMode.Both))
        {
            return Refuse($"보호 모드가 {inputs.Mode}여서 LDAP 보호를 시작하지 않습니다", null);
        }

        if (!string.Equals(inputs.AccountName, RequiredAccount, StringComparison.OrdinalIgnoreCase))
        {
            return Refuse(
                $"SYSTEM 계정이 아니어서 LDAP 보호를 시작하지 않습니다 (계정 {inputs.AccountName})",
                "DLL not injected into LSASS: 실행 계정이 SYSTEM이 아닙니다");
        }

        return new StartDecision(true, null, null);
    }

    private static StartDecision Refuse(string info, string? reason) => new(false, info, reason);
}
