using System.Globalization;
using Purplex.Agent.Communication.Health;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Integration.Tests.Health;

/// <summary>
/// 실제 HTTP 수신(http.sys)으로 지표를 답한다(HEALTH-001 BR-45, BR-46, BR-54). 포트는 설정 값 <c>health.metricsPort</c>다.
/// 계약(Communication.Health): <c>HttpMetricsListener(HealthMetricsBoard board, IAgentLog log) : IMetricsListener</c>.
/// </summary>
public sealed class MetricsEndpointIntegrationTests
{
    private const string TextType = "text/plain; version=0.0.4; charset=utf-8";

    private static readonly string[] MetricNames =
        ["purplex_ldap_queue_pending", "purplex_ldap_queue_size_mb", "purplex_ldap_queue_write_errors_total", "purplex_rpc_queue_pending"];

    // Scenario: HEALTH-001/S-55 실제 HTTP 수신이 루프백 두 주소에서 지표를 답한다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-55")]
    public async Task Start_RealListener_AnswersMetricsOnBothLoopbackNamesAnd404Elsewhere()
    {
        var port = int.Parse(IntegrationValues.Require("health.metricsPort"), CultureInfo.InvariantCulture);
        var board = new HealthMetricsBoard();
        board.Update(HealthSamples.Example with { Metrics = new HealthMetricFigures(12, 0, 0, 0) });
        await using var listener = new HttpMetricsListener(board, new ListAgentLog());
        listener.Start(port);
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

        using var local = await client.GetAsync(new Uri($"http://localhost:{port}/metrics"));
        using var numeric = await client.GetAsync(new Uri($"http://127.0.0.1:{port}/metrics"));
        using var other = await client.GetAsync(new Uri($"http://localhost:{port}/other"));

        foreach (var response in new[] { local, numeric })
        {
            Assert.Equal(200, (int)response.StatusCode);
            Assert.Equal(TextType, response.Content.Headers.ContentType!.ToString());
            var body = await response.Content.ReadAsStringAsync();
            Assert.All(MetricNames, name => Assert.Contains($"\n{name} ", "\n" + body, StringComparison.Ordinal));
        }

        Assert.Equal(404, (int)other.StatusCode);
    }
}
