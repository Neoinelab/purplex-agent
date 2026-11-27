using System.Globalization;
using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Portal;

/// <summary>운영 로그 문구(4.4절 L1~L21). 글자는 스펙 그대로이고 포털이 보낸 messageType은 다듬어 넣는다(BR-41).</summary>
public static class PortalLogText
{
    public const string TooLarge = "포털 메시지가 상한 10485760바이트를 넘어 연결을 닫습니다";
    public const string InsecureSkipVerify = "포털 인증서 검증을 끕니다(PortalInsecureSkipVerify=true). 운영 환경에서는 쓰지 마세요";
    public const string PlainHttp = "포털 주소가 http://라서 토큰과 메시지가 암호화되지 않습니다";
    public const string ShutdownOffSent = "포털에 종료 상태(off)를 보냈습니다";
    public const string UnregisterSent = "포털에 unregister를 보냈습니다";
    public const string TokenFormatInvalid = "토큰 형식이 올바르지 않음";

    public static string Connecting(string url) => $"포털에 연결합니다: {url}";

    public static string Connected(string agentId, string agentIp) =>
        $"포털에 연결했고 register를 보냈습니다 (에이전트 ID {agentId}, 에이전트 IP {agentIp})";

    public static string ConnectFailed(string cause, int consecutiveFailures, TimeSpan delay) =>
        $"포털에 연결하지 못했습니다: {cause} (연속 실패 {consecutiveFailures.ToString(CultureInfo.InvariantCulture)}번, {Seconds(delay)}초 뒤 다시 시도)";

    public static string Disconnected(string cause, TimeSpan delay) =>
        $"포털 연결이 끊겼습니다: {cause} ({Seconds(delay)}초 뒤 다시 연결)";

    public static string TokenMissing(string path) => $"포털 토큰 파일이 없어 인증 헤더 없이 연결합니다: {path}";

    public static string TokenUnusable(string path, string cause) =>
        $"포털 토큰 파일을 쓸 수 없어 인증 헤더 없이 연결합니다: {path} ({cause})";

    public static string TokenRead(string path) => $"포털 토큰을 읽었습니다: {path}";

    /// <summary>L6의 원인. 토큰 값은 어디에도 넣지 않고 예외 형식과 오류 코드만 쓴다.</summary>
    public static string TokenFailureCause(PortalTokenFileRead read)
    {
        ArgumentNullException.ThrowIfNull(read);
        return read.State == PortalTokenFileState.ReadFailed
            ? $"파일을 읽지 못함 ({read.ExceptionType})"
            : $"복호화 실패 (오류 0x{read.ErrorCode.ToString("X8", CultureInfo.InvariantCulture)})";
    }

    public static string UnknownMessage(string messageType) => $"알 수 없는 포털 메시지를 무시합니다: {RpcInputText.Tidy(messageType)}";

    public static string Unreadable(string cause) => $"포털 메시지를 읽지 못해 무시합니다: {cause}";

    public static string TlsMismatch(bool tls, bool addressUsesTls) =>
        $"PortalTls({Lower(tls)})와 포털 주소의 방식({(addressUsesTls ? "https" : "http")})이 맞지 않아 주소의 방식을 따릅니다";

    public static string ShutdownNotSent(string cause) => $"포털에 종료 상태를 보내지 못했습니다: {cause}";

    public static string NotYetHandled(string messageType) =>
        $"아직 처리하지 않는 포털 메시지를 무시합니다: {RpcInputText.Tidy(messageType)}";

    public static string ResponseReceived(string messageType) => $"포털 응답을 받았습니다: {RpcInputText.Tidy(messageType)}";

    public static string HandlerFailed(string messageType, Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return $"포털 메시지를 처리하다 오류가 났습니다: {RpcInputText.Tidy(messageType)}: {PortalFailureText.Describe(failure)}";
    }

    /// <summary>item은 CPU, 디스크, 메모리 중 하나다.</summary>
    public static string UsageUnavailable(string item, Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return $"{item} 사용률을 구하지 못해 0으로 보냅니다: {failure.GetType().Name}";
    }

    public static string UnregisterFailed(string cause) => $"포털에 unregister를 보내지 못했습니다: {cause}";

    /// <summary>초를 소수 첫째 자리까지 적는다(예: 0.5, 60.0).</summary>
    public static string Seconds(TimeSpan delay) => delay.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Lower(bool value) => value ? "true" : "false";
}
