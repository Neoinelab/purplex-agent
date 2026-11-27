using System.Globalization;

namespace Purplex.Agent.Core.Portal;

/// <summary>L3·L4·L14·L21의 원인 글자(BR-24, 4.4절).</summary>
public static class PortalFailureText
{
    public const string HandshakeTimeout = "시간 초과 (30000ms)";
    public const string SendTimeout = "보내기 시간 초과 (10000ms)";
    public const string MessageTooLarge = "메시지 상한 초과";
    public const string NotConnected = "연결되어 있지 않음";
    public const string ShutdownTimeout = "시간 초과 (5000ms)";

    public static string Handshake(PortalHandshakeRejectedException failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        var code = failure.StatusCode.ToString(CultureInfo.InvariantCulture);
        return failure.StatusCode == 401 ? $"HTTP {code} (포털 토큰을 확인하세요)" : $"HTTP {code}";
    }

    public static string PortalClosed(int closeCode) =>
        $"포털이 연결을 닫음 (코드 {closeCode.ToString(CultureInfo.InvariantCulture)})";

    public static string CaFileUnreadable(string path, Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return $"포털 CA 인증서를 읽지 못했습니다: {path} ({failure.GetType().Name})";
    }

    public static string ReceiveError(Exception failure) => $"받기 오류: {Describe(failure)}";

    public static string SendError(Exception failure) => $"보내기 오류: {Describe(failure)}";

    /// <summary>그 밖의 오류. 토큰을 다루지 않는 코드에서 난 예외만 받는다(스펙 5절).</summary>
    public static string Describe(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return $"{failure.GetType().Name}: {failure.Message}";
    }
}
