namespace Purplex.Agent.Core.Health;

/// <summary>지표 요청 하나에 대한 응답. 본문이 없으면 <see cref="Body"/>는 비어 있고 <see cref="ContentType"/>은 null이다.</summary>
public sealed record MetricsReply(int StatusCode, string? ContentType, byte[] Body);

/// <summary>요청 방법과 경로로 응답을 정한다(BR-46). 요청 본문은 읽지 않는다.</summary>
public static class MetricsResponse
{
    public const string TextContentType = "text/plain; version=0.0.4; charset=utf-8";

    private const string MetricsPath = "/metrics";

    public static MetricsReply For(string method, string pathAndQuery, HealthMetricFigures figures)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(pathAndQuery);
        if (!string.Equals(method, "GET", StringComparison.Ordinal))
        {
            return Empty(405);
        }

        // 쿼리 문자열은 무시하고, 경로 비교는 대소문자를 구분한다.
        var query = pathAndQuery.IndexOf('?', StringComparison.Ordinal);
        var path = query < 0 ? pathAndQuery : pathAndQuery[..query];
        return string.Equals(path, MetricsPath, StringComparison.Ordinal)
            ? new MetricsReply(200, TextContentType, MetricsText.Write(figures))
            : Empty(404);
    }

    private static MetricsReply Empty(int statusCode) => new(statusCode, null, []);
}
