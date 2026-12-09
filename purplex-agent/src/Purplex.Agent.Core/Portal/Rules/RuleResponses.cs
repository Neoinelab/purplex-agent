using System.Globalization;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>4.3절 배포 응답 문구(M1~M16, M21). 글자는 스펙 그대로이다.</summary>
public static partial class RuleResponses
{
    private static readonly IReadOnlyList<string> NoErrors = [];

    /// <summary>M1(LDAP) / M2(RPC).</summary>
    public static RuleResponse Applied(RuleDeployKind kind) =>
        Plain(true, kind == RuleDeployKind.Ldap ? "Configuration updated successfully" : "RPC rules updated successfully");

    public static RuleResponse DllNotConnected() =>
        Plain(true, "Configuration updated successfully (LDAP DLL이 연결되어 있지 않아 적용은 DLL이 연결된 뒤 확인합니다)");

    public static RuleResponse MissingDocument() => Plain(false, "규칙 배포 요청에 document 문자열이 없습니다");

    public static RuleResponse ProtectionOff(RuleDeployKind kind, ProtectionMode mode) =>
        Plain(false, $"{RuleKindText.Label(kind)} 보호가 꺼져 있습니다 (ProtectionMode={mode})");

    public static RuleResponse NotStarted(RuleDeployKind kind, RuleStartFailure cause)
    {
        var text = cause switch
        {
            RuleStartFailure.NotSystem => "실행 계정이 SYSTEM이 아닙니다",
            RuleStartFailure.OffsetsUnavailable => "함수 위치를 구하지 못했습니다",
            _ => "시작 경로 오류",
        };
        return Plain(false, $"{RuleKindText.Label(kind)} 보호가 시작되지 않았습니다 ({text})");
    }

    public static RuleResponse QueueTimeout(RuleDeployKind kind) =>
        Plain(false, $"{RuleKindText.Label(kind)} 규칙 처리 차례를 60초 안에 얻지 못해 배포하지 않았습니다");

    /// <summary>M8·M9·M10. 오류 목록 전체를 받은 순서 그대로 validation_errors에 싣는다.</summary>
    public static RuleResponse ValidationFailed(IReadOnlyList<string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return new RuleResponse(false, RuleValidationText.MessageOf(errors), errors);
    }

    public static RuleResponse SaveFailed(string exceptionType) =>
        Plain(false, $"규칙 파일을 저장하지 못해 이전 규칙을 유지합니다: {exceptionType}");

    public static RuleResponse SharedMemoryFailed(string error, bool fileRestored) =>
        Plain(false, $"공유 메모리에 쓰지 못했습니다: {error} ({RuleRestoreText.FileOnly(fileRestored)})");

    public static RuleResponse FilterNotApplied(string reason) =>
        Plain(false, $"RPC 규칙은 적용했지만 Windows 내장 RPC 필터를 적용하지 못했습니다: {reason}");

    /// <summary>M14. DLL이 보낸 이유는 제어 문자를 바꾸고 길이를 잘라 넣는다(BR-47).</summary>
    public static RuleResponse DllRejected(string reason, IReadOnlyList<string> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        return Plain(false, $"LDAP DLL이 규칙을 거부했습니다: {RpcInputText.Tidy(reason)} ({RuleRestoreText.FromNotes(notes)})");
    }

    /// <summary>M15. 같은 규칙을 쓴 수와 기다린 시간을 알린다(PORTAL-004 BR-17).</summary>
    public static RuleResponse DllNoResponse(int writes, int waitSeconds, IReadOnlyList<string> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        var waited = string.Create(CultureInfo.InvariantCulture, $"같은 규칙을 {writes}번 쓰고 {waitSeconds}초 기다림");
        return Plain(false, $"LDAP DLL의 적용 보고가 없습니다 (no_response, {waited}) ({RuleRestoreText.FromNotes(notes)})");
    }

    public static RuleResponse DllMismatch() =>
        Plain(false, "LDAP DLL이 보고한 해시가 에이전트와 다릅니다 (DLL은 이 규칙을 적용했고 되돌리지 않았습니다)");

    public static RuleResponse Unexpected(string exceptionType) =>
        Plain(false, $"규칙 배포를 처리하다 오류가 났습니다 ({exceptionType})");

    private static RuleResponse Plain(bool success, string message) => new(success, message, NoErrors);
}
