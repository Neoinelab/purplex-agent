using System.Text;

namespace Purplex.Agent.Core.Collector;

/// <summary>
/// 원인 글자 C1~C10(COLL-001 4.7절). L403·L410·상태 사유·전송 결과에 같은 글자가 들어간다.
/// 인증서·개인키·CA 내용은 넣지 않고 경로와 예외 형식만 넣는다(BR-62).
/// </summary>
public static class CollectorCause
{
    public const string CertificatePathMissing = "mTLS 클라이언트 인증서가 설정되지 않았습니다 (GrpcTlsCertPath가 비어 있음)";
    public const string KeyPathMissing = "mTLS 클라이언트 개인키가 설정되지 않았습니다 (GrpcTlsKeyPath가 비어 있음)";
    public const string ConnectTimeout = "연결 시간 초과 (5000ms)";
    public const string WriteTimeout = "쓰기 시간 초과 (5000ms)";
    public const string NoTargets = "연결할 Collector가 없습니다";
    public const string AllPaused = "모든 Collector가 다시 연결을 기다리는 중입니다";

    /// <summary>L408·L410에 쓰는 응답 시간 초과 글자.</summary>
    public const string MembersTimeout = "응답 시간 초과 (5000ms)";
    public const string CloseTimeout = "응답 시간 초과 (10000ms)";
    public const string NoMembers = "구성원이 없음";

    private const int MaxDetail = 200;

    /// <summary>C3. 인증서·개인키를 읽지 못함, 형식 오류, 짝이 맞지 않음.</summary>
    public static string CertificateUnreadable(string path, Exception exception) =>
        $"mTLS 클라이언트 인증서를 읽지 못했습니다: {path} ({TypeOf(exception)})";

    /// <summary>C4.</summary>
    public static string CaUnreadable(string path, Exception exception) =>
        $"Collector CA 인증서를 읽지 못했습니다: {path} ({TypeOf(exception)})";

    /// <summary>C7. statusName은 gRPC 상태 이름(예 Unavailable)이다.</summary>
    public static string GrpcStatus(string statusName, string detail) => $"gRPC {statusName}: {Tidy(detail)}";

    /// <summary>C8.</summary>
    public static string Unexpected(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return $"{TypeOf(exception)}: {Tidy(exception.Message)}";
    }

    /// <summary>상태 사유와 로그 한 줄이 길어지거나 가짜 줄이 생기지 않게 제어 문자를 공백으로 바꾸고 200글자에서 자른다(4.7절). Collector가 돌려준 글자에도 쓴다.</summary>
    internal static string Tidy(string text)
    {
        var result = new StringBuilder(Math.Min(text.Length, MaxDetail));
        foreach (var character in text.AsSpan(0, Math.Min(text.Length, MaxDetail)))
        {
            result.Append(char.IsControl(character) ? ' ' : character);
        }

        return result.ToString();
    }

    private static string TypeOf(Exception exception) => exception.GetType().Name;
}
