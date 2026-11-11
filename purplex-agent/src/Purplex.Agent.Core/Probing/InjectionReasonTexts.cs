using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Probing;

/// <summary>주입 조사 상태 사유 문구(RPC-002 4.1절). 프로세스 목록 글자는 RPC 적용 실패 사유와 같은 코드를 쓴다(BR-17).</summary>
public static class InjectionReasonTexts
{
    private const string NotInjectedPrefix = "RPC protection not injected: ";
    private const string UnknownPrefix = "RPC injection status unknown: ";

    /// <summary>PID 오름차순으로 5개까지 적고 나머지 수를 붙인다. 순서는 받는 쪽이 정한다.</summary>
    public static string NotInjected(IReadOnlyList<RpcProcess> confirmedGaps) =>
        NotInjectedPrefix + RpcReasonTexts.ProcessList([.. confirmedGaps.OrderBy(process => process.ProcessId)]);

    /// <summary>원인은 <see cref="ScanResult.FailureReason"/>의 글자다. 예외 메시지가 들어 있지 않다.</summary>
    public static string StatusUnknown(string cause) => UnknownPrefix + cause;
}
