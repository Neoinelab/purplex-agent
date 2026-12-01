using System.Globalization;
using System.Text;

namespace Purplex.Agent.Core.Health;

/// <summary>Prometheus 텍스트 형식 0.0.4 본문(4.5절). UTF-8, 줄 끝은 \n이고 마지막 줄도 \n으로 끝난다.</summary>
public static class MetricsText
{
    private static readonly UTF8Encoding Utf8 = new(false);

    public static byte[] Write(HealthMetricFigures figures)
    {
        ArgumentNullException.ThrowIfNull(figures);
        var text = new StringBuilder();
        Add(text, new("purplex_ldap_queue_pending", "gauge", "LDAP 이벤트 중 아직 Collector에 가지 않은 수"), Whole(figures.LdapPending));
        Add(text, new("purplex_ldap_queue_size_mb", "gauge", "LDAP WAL 세그먼트 파일 크기 합(MB)"), Megabytes(figures.LdapQueueSizeMb));
        Add(text, new("purplex_ldap_queue_write_errors_total", "counter", "LDAP WAL 쓰기 시도가 실패한 횟수(서비스 시작부터)"), Whole(figures.LdapWriteErrors));
        Add(text, new("purplex_rpc_queue_pending", "gauge", "RPC 이벤트 중 아직 Collector에 가지 않은 수"), Whole(figures.RpcPending));
        return Utf8.GetBytes(text.ToString());
    }

    private static void Add(StringBuilder text, MetricHeader header, string value) =>
        text.Append("# HELP ").Append(header.Name).Append(' ').Append(header.Help).Append('\n')
            .Append("# TYPE ").Append(header.Name).Append(' ').Append(header.Kind).Append('\n')
            .Append(header.Name).Append(' ').Append(value).Append('\n');

    private sealed record MetricHeader(string Name, string Kind, string Help);

    private static string Whole(long value) => value.ToString(CultureInfo.InvariantCulture);

    // 정수면 소수점 없이, 아니면 둘째 자리까지 적는다(BR-23).
    private static string Megabytes(double value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture);
}
