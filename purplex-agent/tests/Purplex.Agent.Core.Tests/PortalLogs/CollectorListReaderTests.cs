using System.Text;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Collectors;
using Purplex.Agent.Core.Tests.Contracts;

namespace Purplex.Agent.Core.Tests.PortalLogs;

/// <summary>Collector 목록 응답 읽기와 요청 주소(PORTAL-003 BR-44, BR-46~BR-50).</summary>
public sealed class CollectorListReaderTests
{
    private const string Skipped = "상태 값이 없는 Collector 노드를 건너뜁니다: ";
    private const string Malformed = "형식이 잘못된 Collector 노드를 건너뜁니다: ";

    private static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);

    private static string BodyOf(string source) =>
        source.StartsWith("fixture:", StringComparison.Ordinal) ? ContractSamples.ReadText("portal-rest/" + source[8..]) : source;

    private static string NodeLine(CollectorNode node) => $"{node.Id}={node.Ip}:{node.GrpcPort}";

    private static string None(int received) => $"실행 중(RUNNING)인 Collector가 없습니다 (받은 노드 {received}개)";

    private static void AssertRead(string body, string nodes, string[] warnings)
    {
        var result = CollectorListReader.Read(Utf8(BodyOf(body)));

        Assert.False(result.Failed);
        Assert.Equal(nodes, string.Join(",", result.Nodes.Select(NodeLine)));
        var expected = warnings.Select(text => new PortalLogEntry(PortalLogSeverity.Warning, text)).ToList();
        if (result.Nodes.Count > 0)
        {
            var addresses = string.Join(", ", result.Nodes.Select(node => $"{node.Ip}:{node.GrpcPort}"));
            expected.Add(new PortalLogEntry(PortalLogSeverity.Information, $"Collector 목록을 받았습니다: 실행 중 {result.Nodes.Count}개 ({addresses})"));
        }

        Assert.Equal(expected, result.Logs);
    }

    // Scenario: PORTAL-003/S-47 응답 배열에서 실행 중이고 형식이 맞는 노드만 남기고 경고를 정한다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-47")]
    [InlineData("fixture:collectors-running.portal.json", "c1=10.0.80.11:3030,c2=10.0.80.12:3030")]
    [InlineData("""[{"id":"c1","ip":" 10.0.80.11 ","grpcPort":3030,"status":"running"}]""", "c1=10.0.80.11:3030")]
    public void Read_RunningNodesOnly_KeepsThemWithoutWarnings(string body, string nodes)
    {
        AssertRead(body, nodes, []);
    }

    // Scenario: PORTAL-003/S-47 응답 배열에서 실행 중이고 형식이 맞는 노드만 남기고 경고를 정한다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-47")]
    public void Read_MixedFixture_KeepsRunningNodeAndWarnsOnMissingStatus()
    {
        AssertRead("fixture:collectors-mixed.portal.json", "c1=10.0.80.11:3030", [Skipped + "2번째 노드 (id c2)"]);
    }

    // Scenario: PORTAL-003/S-47 응답 배열에서 실행 중이고 형식이 맞는 노드만 남기고 경고를 정한다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-47")]
    [InlineData("fixture:collectors-none.portal.json", 0, null)]
    [InlineData("""[{"id":"c1","ip":"10.0.80.11","grpcPort":3030,"status":"STOPPED"}]""", 1, null)]
    [InlineData("""[{"id":"c1","ip":"10.0.80.11","grpcPort":3030,"status":null}]""", 1, Skipped + "1번째 노드 (id c1)")]
    [InlineData("""[{"id":"c1","ip":"10.0.80.11","grpcPort":0,"status":"RUNNING"}]""", 1, Malformed + "1번째 노드 (id c1): grpcPort가 1~65535 정수가 아님")]
    [InlineData("""[{"id":"c1","ip":"10.0.80.11","grpcPort":"3030","status":"RUNNING"}]""", 1, Malformed + "1번째 노드 (id c1): grpcPort가 1~65535 정수가 아님")]
    [InlineData("""[{"id":"c1","ip":"","grpcPort":3030,"status":"RUNNING"}]""", 1, Malformed + "1번째 노드 (id c1): ip 없음")]
    [InlineData("[5]", 1, Malformed + "1번째 노드 (id ): 객체가 아님")]
    [InlineData("""[{"Id":"c1","IP":"10.0.80.11","GrpcPort":3030,"Status":"RUNNING"}]""", 1, Skipped + "1번째 노드 (id )")]
    public void Read_NoUsableNode_WarnsAboutNodeAndAboutEmptyResult(string body, int received, string? nodeWarning)
    {
        var warnings = nodeWarning is null ? new[] { None(received) } : [nodeWarning, None(received)];

        AssertRead(body, string.Empty, warnings);
    }

    // Scenario: PORTAL-003/S-47 응답 배열에서 실행 중이고 형식이 맞는 노드만 남기고 경고를 정한다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-47")]
    public void Read_TwentyFiveNodesWithoutStatus_LogsOnlyTwentyNodeWarningsThenCountsSkipped()
    {
        var body = "[" + string.Join(",", Enumerable.Range(1, 25).Select(i => $$"""{"id":"n{{i}}","ip":"10.0.0.{{i}}","grpcPort":3030}""")) + "]";
        var warnings = Enumerable.Range(1, 20).Select(i => $"{Skipped}{i}번째 노드 (id n{i})").Append(None(25) + " (건너뛴 노드 5개)").ToArray();

        AssertRead(body, string.Empty, warnings);
    }

    // Scenario: PORTAL-003/S-48 배열이 아니거나 너무 큰 응답은 요청 실패이다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-48")]
    [InlineData("not json")]
    [InlineData("""{"items":[]}""")]
    [InlineData("")]
    public void Read_NotJsonArray_FailsWithR314Cause(string body)
    {
        var result = CollectorListReader.Read(Utf8(body));

        Assert.True(result.Failed);
        Assert.Equal("응답이 JSON 배열이 아님", result.FailureCause);
        Assert.Empty(result.Nodes);
    }

    // Scenario: PORTAL-003/S-48 배열이 아니거나 너무 큰 응답은 요청 실패이다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-48")]
    public void Read_BodyOverOneMegabyte_FailsWithLimitCause()
    {
        var body = "[" + new string(' ', 1048575) + "]";

        var result = CollectorListReader.Read(Utf8(body));

        Assert.Equal(1048577, body.Length);
        Assert.True(result.Failed);
        Assert.Equal("응답이 상한 1048576바이트를 넘음", result.FailureCause);
    }

    // Scenario: PORTAL-003/S-49 요청 주소는 기준 주소 뒤에 /api/cluster/collectors/running을 붙인다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-49")]
    [InlineData("https://mgmt-server:443", "https://mgmt-server:443/api/cluster/collectors/running")]
    [InlineData("http://10.0.0.9:18080/", "http://10.0.0.9:18080/api/cluster/collectors/running")]
    [InlineData("https://portal.example/purplex", "https://portal.example/purplex/api/cluster/collectors/running")]
    public void From_ServerPortalUrl_AppendsCollectorPath(string address, string expected)
    {
        var url = CollectorListUrl.From(address);

        Assert.Equal(expected, url);
    }
}
