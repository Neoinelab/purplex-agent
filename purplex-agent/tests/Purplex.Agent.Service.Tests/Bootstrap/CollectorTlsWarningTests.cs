using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Bootstrap;

/// <summary>검증 생략 경고 L409는 TLS를 쓸 때 서비스 시작에서 한 번만 남는다(COLL-001 BR-60, BR-64).</summary>
public sealed class CollectorTlsWarningTests
{
    private const string SkipWarning = "Collector 인증서 검증을 생략합니다 (GrpcInsecureSkipVerify=true). 운영 환경에서는 쓰지 마세요";

    // Scenario: COLL-001/S-50 검증 생략 경고는 TLS를 쓸 때 시작에서 한 번만 남긴다
    [Theory]
    [Trait("Scenario", "COLL-001/S-50")]
    [InlineData("true", "true", 1)]
    [InlineData("true", "false", 0)]
    [InlineData("false", "true", 0)]
    public async Task Start_TlsAndSkipVerify_WarnsOncePerStart(string tls, string skip, int warnings)
    {
        using var rig = new CollectorRig(new CollectorRigOptions
        {
            Settings = new Dictionary<string, string> { ["GrpcTls"] = tls, ["GrpcInsecureSkipVerify"] = skip },
        });
        await rig.Rig.StartConnectedAsync();
        rig.StartConsumer();

        for (var round = 0; round < 10; round++)
        {
            rig.EnqueueLdap(1);
            Assert.True(rig.WaitForQueueEmpty());
            rig.Rig.AdvanceSeconds(2);
        }

        Assert.Equal(warnings, rig.Log.CountOf("WRN", SkipWarning));
    }
}
