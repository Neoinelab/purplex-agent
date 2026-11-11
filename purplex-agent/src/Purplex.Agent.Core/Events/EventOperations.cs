namespace Purplex.Agent.Core.Events;

/// <summary>Operation 이름과 이벤트 번호(BR-82). 이름 목록이 읽기 검사와 정규화에 같이 쓰인다.</summary>
internal static class EventOperations
{
    public static bool IsKnown(string operation) => NumberOf(operation) != 0;

    public static int NumberOf(string operation) => operation switch
    {
        "protection_added" => 257,
        "protection_removed" => 258,
        "add" => 259,
        "delete" => 260,
        "modify" => 261,
        "modifydn" => 262,
        "search" => 263,
        "compare" => 264,
        "extended" => 265,
        "config_updated" => 266,
        "config_rejected" => 267,
        "dll_counters" => 268,
        _ => 0,
    };

    public static bool IsManagement(string operation) =>
        operation is "protection_added" or "protection_removed" or "config_updated" or "config_rejected" or "dll_counters";

    public static bool CarriesStatus(string operation) => operation is "protection_added" or "protection_removed";
}
