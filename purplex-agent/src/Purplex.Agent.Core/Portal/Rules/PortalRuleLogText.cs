using System.Globalization;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>규칙 배포·조회·선적재 로그 문구 D1~D15(4.4절). 글자는 스펙 그대로이다.</summary>
public static class PortalRuleLogText
{
    public static string Received(RuleDeployKind kind, int bytes) =>
        $"포털 규칙 배포를 받았습니다: {RuleKindText.Label(kind)} ({bytes.ToString(CultureInfo.InvariantCulture)}바이트)";

    public static string Finished(RuleDeployKind kind, string message) =>
        $"포털 규칙 배포를 마쳤습니다: {RuleKindText.Label(kind)}: {message}";

    public static string DeployFailed(RuleDeployKind kind, string message) =>
        $"포털 규칙 배포가 실패했습니다: {RuleKindText.Label(kind)}: {message}";

    public static string ValidationError(string error) => $"포털 규칙 문서의 검증 오류: {error}";

    public static string PreloadStart(RuleDeployKind kind, string url) =>
        $"포털에서 규칙을 미리 받습니다: {RuleKindText.Label(kind)} ({url})";

    public static string PreloadRetry(RuleDeployKind kind, string cause, int attempt) =>
        $"포털에서 규칙을 미리 받지 못했습니다: {RuleKindText.Label(kind)}: {cause} (시도 {attempt.ToString(CultureInfo.InvariantCulture)}/3, 5초 뒤 다시 시도)";

    public static string PreloadGaveUp(RuleDeployKind kind, string cause) =>
        $"포털에서 규칙을 미리 받지 못해 디스크 규칙으로 진행합니다: {RuleKindText.Label(kind)}: {cause}";

    public static string PreloadSame(RuleDeployKind kind) =>
        $"포털에서 받은 규칙이 디스크 규칙과 같아 적용하지 않습니다: {RuleKindText.Label(kind)}";

    public static string PreloadEmpty(RuleDeployKind kind) =>
        $"포털에 배포된 규칙이 없어 디스크 규칙으로 진행합니다: {RuleKindText.Label(kind)}";

    public static string PreloadApplied(RuleDeployKind kind, string message) =>
        $"포털에서 미리 받은 규칙을 적용했습니다: {RuleKindText.Label(kind)}: {message}";

    public static string PreloadNotApplied(RuleDeployKind kind, string message) =>
        $"포털에서 미리 받은 규칙을 적용하지 못했습니다: {RuleKindText.Label(kind)}: {message}";

    public static string PreloadSkipped(RuleDeployKind kind) =>
        $"보호가 꺼져 있거나 시작하지 않아 포털에서 규칙을 미리 받지 않습니다: {RuleKindText.Label(kind)}";

    public static string PullAnswered(string messageType, bool ruleUpdated) =>
        $"포털 규칙 조회에 응답했습니다: {RpcInputText.Tidy(messageType)} (ruleUpdated {(ruleUpdated ? "true" : "false")})";

    public static string PullFailed(string messageType, string message) =>
        $"포털 규칙 조회에 실패로 응답했습니다: {RpcInputText.Tidy(messageType)}: {message}";

    public static string Unexpected(RuleDeployKind kind, Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return $"포털 규칙 배포를 처리하다 오류가 났습니다: {RuleKindText.Label(kind)}: {failure.GetType().Name}: {failure.Message}";
    }
}
