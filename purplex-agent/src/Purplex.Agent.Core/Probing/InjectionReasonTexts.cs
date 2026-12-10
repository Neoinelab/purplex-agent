using Purplex.Agent.Core.RpcInjection;
using System.Globalization;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Core.Probing;

/// <summary>주입 조사 상태 사유 문구(RPC-002 4.1절). 프로세스 목록 글자는 RPC 적용 실패 사유와 같은 코드를 쓴다(BR-17).</summary>
public static class InjectionReasonTexts
{
    private const string NotInjectedPrefix = "RPC protection not injected: ";
    private const string UnknownPrefix = "RPC injection status unknown: ";

    /// <summary>
    /// PID 오름차순으로 5개까지 적고 나머지 수를 붙인다. 순서는 받는 쪽이 정한다.
    /// 시도한 프로세스(PID → 시도 수)는 <c>이름(PID, 시도 n번)</c>으로 적는다(PORTAL-004 BR-49).
    /// </summary>
    public static string NotInjected(IReadOnlyList<RpcProcess> confirmedGaps, IReadOnlyDictionary<long, string>? attempts = null) =>
        NotInjectedPrefix + RpcReasonTexts.ProcessList(
            [.. confirmedGaps.OrderBy(process => process.ProcessId)],
            process => attempts is not null && attempts.TryGetValue(process.ProcessId, out var note)
                ? $"{RpcReasonTexts.Describe(process)[..^1]}, {note})"
                : RpcReasonTexts.Describe(process));

    /// <summary>원인은 <see cref="ScanResult.FailureReason"/>의 글자다. 예외 메시지가 들어 있지 않다.</summary>
    /// <summary>시도 수와, 마지막 시도가 실패했거나 DLL이 해제됐으면 그 이유.</summary>
    internal static string AttemptNote(RpcAttemptEntry entry)
    {
        var count = string.Create(CultureInfo.InvariantCulture, $"시도 {entry.Attempts}번");
        return entry is { Last.Result.Succeeded: true, ReleaseReason: null }
            ? count
            : $"{count}, 이유: {RpcMissingVerdict.Of(entry, retryAllowed: false).Detail}";
    }

    public static string StatusUnknown(string cause) => UnknownPrefix + cause;
}
