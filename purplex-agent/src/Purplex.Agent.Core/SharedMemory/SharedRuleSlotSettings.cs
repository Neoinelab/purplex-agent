using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.SharedMemory;

/// <summary>칸 정보·머리말에 적어 DLL에 넘기는 설정 값.</summary>
public sealed record SharedRuleSlotSettings(
    int CheckIntervalSec,
    int EventQueueMaxLines,
    int CounterReportIntervalSec = AgentSettingDefaults.DllCounterReportIntervalSec)
{
    /// <summary>RPC 칸은 RPC 전용 줄 수 상한을 쓴다. 확인 간격과 카운터 보고 주기는 LDAP과 같다.</summary>
    public static SharedRuleSlotSettings ForRpc(AgentSettings settings) =>
        new(settings.RuleCheckIntervalSec, settings.RpcNativeEventQueueMaxLines, settings.DllCounterReportIntervalSec);
}
