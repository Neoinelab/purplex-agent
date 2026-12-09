using System.Globalization;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Applying;

/// <summary>RPC 적용 실패 사유 문구(RPC-001 4.6절). 글자가 상태 응답에 그대로 나간다.</summary>
internal static class RpcReasonTexts
{
    internal const string Prefix = "RPC rules not applied by hook: ";
    private const int ListLimit = 5;

    public static string NotApplied(string detail) => $"{Prefix}{detail}";

    public static string Rejected(RpcPublishedDocument document, IReadOnlyList<RpcProcess> processes, string reason) =>
        $"{Prefix}DLL이 거부함 (일련번호 {Number(document.Sequence)}, 해시 {document.Hash}, 프로세스 {ProcessList(processes)}): {Reason(reason)}";

    public static string Mismatch(RpcPublishedDocument document, IReadOnlyList<RpcProcess> processes) =>
        $"{Prefix}해시 불일치 (일련번호 {Number(document.Sequence)}, 프로세스 {ProcessList(processes)})";

    public static string NoReport(RpcPublishedDocument document, IReadOnlyList<RpcProcess> processes) =>
        $"{Prefix}적용 보고 없음 (일련번호 {Number(document.Sequence)}, 프로세스 {ProcessList(processes)})";

    /// <summary>`이름(pid)`를 쉼표로 잇고 5개까지만 적는다. 남은 수는 뒤에 붙이고, 이름이 비면 ?를 쓴다(BR-54).</summary>
    public static string ProcessList(IReadOnlyList<RpcProcess> processes) => ProcessList(processes, Describe);

    /// <summary>프로세스 하나를 적는 방법만 바꾼 목록.</summary>
    public static string ProcessList(IReadOnlyList<RpcProcess> processes, Func<RpcProcess, string> describe)
    {
        var shown = string.Join(", ", processes.Take(ListLimit).Select(describe));
        return processes.Count > ListLimit ? $"{shown} (+{Number((ulong)(processes.Count - ListLimit))} more)" : shown;
    }

    /// <summary>DLL이 보낸 거부 이유. 줄에서 온 글자라 로그와 상태 응답에 넣기 전에 다듬는다(BR-67).</summary>
    public static string Reason(string reason) => RpcInputText.Tidy(reason);

    public static string Describe(RpcProcess process) =>
        $"{(process.Name.Length == 0 ? "?" : RpcInputText.Tidy(process.Name))}({process.ProcessId.ToString(CultureInfo.InvariantCulture)})";

    private static string Number(ulong value) => value.ToString(CultureInfo.InvariantCulture);
}
