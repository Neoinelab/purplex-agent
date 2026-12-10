using Purplex.Agent.Core.Collector;

namespace Purplex.Agent.Core.Tests.Collector;

/// <summary>gRPC 전용 경로가 비면 공용 Tls 경로를 쓴다(COLL-001 BR-59).</summary>
public sealed class CollectorTlsFallbackTests
{
    // Scenario: COLL-001/S-78 gRPC 인증서 경로가 비면 Tls 경로를 대신 쓴다
    [Theory]
    [Trait("Scenario", "COLL-001/S-78")]
    [InlineData("", @"C:\t\common.pem")]
    [InlineData(@"C:\t\grpc.pem", @"C:\t\grpc.pem")]
    public void Pick_GrpcPathOrCommonPath_PrefersGrpcPath(string grpcPath, string expected)
    {
        var picked = CollectorTlsSettings.Pick(grpcPath, @"C:\t\common.pem");

        Assert.Equal(expected, picked);
    }
}
