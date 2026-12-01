using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>
/// 지표 요청의 응답 표(HEALTH-001 BR-46). 계약(Core.Health): <c>MetricsResponse.For(string method, string pathAndQuery, HealthMetricFigures figures)</c>가
/// <c>MetricsReply(int StatusCode, string? ContentType, byte[] Body)</c>를 돌려준다.
/// </summary>
public sealed class MetricsResponseTests
{
    private const string TextType = "text/plain; version=0.0.4; charset=utf-8";

    private static readonly HealthMetricFigures Judged = new(12, 0, 0, 0);

    // Scenario: HEALTH-001/S-53 요청 방법과 경로로 응답을 정한다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-53")]
    [InlineData("GET", "/metrics")]
    [InlineData("GET", "/metrics?x=1")]
    public void For_GetMetrics_AnswersTwoHundredWithTextBody(string method, string path)
    {
        var reply = MetricsResponse.For(method, path, Judged);

        Assert.Equal(200, reply.StatusCode);
        Assert.Equal(TextType, reply.ContentType);
        Assert.Equal(HealthSamples.Utf8(HealthSamples.FileText("metrics.txt") + "\n"), reply.Body);
    }

    // Scenario: HEALTH-001/S-53 요청 방법과 경로로 응답을 정한다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-53")]
    [InlineData("GET", "/Metrics", 404)]
    [InlineData("GET", "/", 404)]
    [InlineData("GET", "/metrics/extra", 404)]
    [InlineData("POST", "/metrics", 405)]
    [InlineData("HEAD", "/metrics", 405)]
    public void For_OtherPathOrMethod_AnswersWithEmptyBody(string method, string path, int code)
    {
        var reply = MetricsResponse.For(method, path, Judged);

        Assert.Equal(code, reply.StatusCode);
        Assert.Empty(reply.Body);
    }
}
