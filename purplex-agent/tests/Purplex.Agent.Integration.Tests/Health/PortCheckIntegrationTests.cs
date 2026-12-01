using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Purplex.Agent.Communication.Health;

namespace Purplex.Agent.Integration.Tests.Health;

/// <summary>
/// 445 검사와 같은 연결 코드를 시험이 연 루프백 포트로 확인한다(HEALTH-001 BR-9, BR-54). 실제 445에는 연결하지 않는다.
/// 계약(Communication.Health): <c>LoopbackPortProbe : ILoopbackPortProbe</c>는 public이고 인수 없는 생성자를 가진다.
/// </summary>
public sealed class PortCheckIntegrationTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(2000);

    // Scenario: HEALTH-001/S-16 실제 TCP 연결로 열린 루프백 포트와 닫힌 포트를 구분한다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-16")]
    public async Task CanConnectAsync_OpenAndClosedLoopbackPorts_AreReachedAndNotReached()
    {
        using var open = new TcpListener(IPAddress.Loopback, 0);
        open.Start();
        var openPort = ((IPEndPoint)open.LocalEndpoint).Port;
        var closedPort = ClosedPort();
        var probe = new LoopbackPortProbe();

        var reached = await probe.CanConnectAsync(openPort, Limit, CancellationToken.None);
        var watch = Stopwatch.StartNew();
        var notReached = await probe.CanConnectAsync(closedPort, Limit, CancellationToken.None);
        watch.Stop();

        Assert.True(reached);
        Assert.False(notReached);
        Assert.True(watch.Elapsed < TimeSpan.FromMilliseconds(2500), $"닫힌 포트 확인이 {watch.ElapsedMilliseconds}ms 걸렸습니다");
    }

    // 빈 포트를 잠깐 열었다 닫아 지금 아무도 받지 않는 포트 번호를 얻는다.
    private static int ClosedPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
