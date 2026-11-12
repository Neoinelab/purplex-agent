using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Startup;

/// <summary>
/// RPC 시작 경로의 안전 잠금(RPC-004 BR-6). 모드, 서비스 모드, 계정 순으로 보고 처음 거짓인 조건의 로그만 돌려준다.
/// LDAP 잠금과 달리 모드를 맨 위에 두어 <c>Ldap</c> 모드에서 RPC 로그가 한 줄도 생기지 않게 한다.
/// </summary>
public sealed class RpcStartGate
{
    /// <summary>시작을 허락하는 유일한 계정.</summary>
    public string AllowedAccount { get; } = "SYSTEM";

    public StartDecision Decide(StartInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Mode is not (ProtectionMode.Rpc or ProtectionMode.Both))
        {
            return new StartDecision(false, null, null);
        }

        if (!inputs.IsService)
        {
            return new StartDecision(false, "서비스로 실행되지 않아 RPC 보호를 시작하지 않습니다", null);
        }

        if (!string.Equals(inputs.AccountName, AllowedAccount, StringComparison.OrdinalIgnoreCase))
        {
            return new StartDecision(
                false,
                $"SYSTEM 계정이 아니어서 RPC 보호를 시작하지 않습니다 (계정 {inputs.AccountName})",
                "RPC rules not applied by hook: 실행 계정이 SYSTEM이 아닙니다");
        }

        return new StartDecision(true, null, null);
    }
}
