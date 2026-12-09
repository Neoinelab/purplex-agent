using System.Globalization;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Applying;

/// <summary>실패한 갱신, 그때의 LSASS PID, 실패를 정한 시각으로 미적용 기록을 만든다(PORTAL-004 BR-27의 9~11줄).</summary>
internal sealed record LdapFailureStamp(LdapUpdate Update, long? ProcessId, DateTimeOffset At)
{
    public NotAppliedRecord NoResponse() => Record(
        NotAppliedReasons.NoResponse,
        Update.LastSequence,
        $"LDAP DLL이 같은 규칙을 {Number((ulong)Update.Writes)}번 써도 응답하지 않았습니다 (일련번호 {Number(Update.FirstSequence)}~{Number(Update.LastSequence)}, 해시 {Update.Document.DocumentHash})");

    public NotAppliedRecord Rejected(LdapEventEntry report)
    {
        var sequence = (ulong)report.ConfigSequence;
        return Record(
            NotAppliedReasons.Rejected,
            sequence,
            $"LDAP DLL이 규칙을 거부했습니다 (일련번호 {Number(sequence)}, 해시 {Update.Document.DocumentHash}): {RpcInputText.Tidy(report.Reason)}");
    }

    public NotAppliedRecord Mismatch(ulong sequence) => Record(
        NotAppliedReasons.Fail,
        sequence,
        $"LDAP DLL이 보고한 해시가 에이전트와 다릅니다 (일련번호 {Number(sequence)})");

    private NotAppliedRecord Record(string reason, ulong sequence, string detail) => new()
    {
        Reason = reason,
        ProcessId = ProcessId,
        Attempts = Update.Writes,
        Detail = detail,
        OccurredAt = At,
        Sequence = sequence,
        DocumentHash = Update.Document.DocumentHash,
    };

    private static string Number(ulong value) => value.ToString(CultureInfo.InvariantCulture);
}
