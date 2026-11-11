using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.SharedMemory;

/// <summary>칸 정보에 함께 적어 DLL에 넘기는 설정 값.</summary>
public sealed record SharedRuleSlotSettings(int CheckIntervalSec, int EventQueueMaxLines)
{
    /// <summary>RPC 칸은 RPC 전용 줄 수 상한을 쓴다. 확인 간격은 LDAP과 같다.</summary>
    public static SharedRuleSlotSettings ForRpc(AgentSettings settings) =>
        new(settings.RuleCheckIntervalSec, settings.RpcNativeEventQueueMaxLines);
}
