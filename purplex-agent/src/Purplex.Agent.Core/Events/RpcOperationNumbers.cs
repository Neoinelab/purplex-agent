namespace Purplex.Agent.Core.Events;

/// <summary>RPC Operation 이름과 이벤트 번호(RPC-001 4.5절). 0이면 RPC 파이프에서 모르는 값이다.</summary>
internal static class RpcOperationNumbers
{
    public static int Of(string operation) => operation switch
    {
        "call" => 513,
        "protection_added" => 514,
        "protection_removed" => 515,
        "config_updated" => 516,
        "config_rejected" => 517,
        "dll_counters" => 518,
        _ => 0,
    };
}
