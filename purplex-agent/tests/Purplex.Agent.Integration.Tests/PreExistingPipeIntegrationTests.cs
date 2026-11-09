using System.IO.Pipes;
using System.Security.AccessControl;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Integration.Tests.Support;

namespace Purplex.Agent.Integration.Tests;

/// <summary>먼저 있던 파이프와 옛 클라이언트가 연결을 쥔 경우를 실제 named pipe로 확인한다(BR-45~47).</summary>
public sealed class PreExistingPipeIntegrationTests
{
    private sealed class CountingObserver : IPipeServerObserver
    {
        private int _lines;

        public int Lines => Volatile.Read(ref _lines);

        public void LineReceived(ReadOnlyMemory<byte> line) => Interlocked.Increment(ref _lines);

        public void ConnectionChanged(bool connected)
        {
        }
    }

    private static NamedPipeServerStream PreCreate(ChannelFixture fixture, bool everyoneCanWrite)
    {
        PipeSecurity? security = null;
        if (everyoneCanWrite)
        {
            security = new PipeSecurity();
            security.AddAccessRule(new PipeAccessRule(ChannelFixture.Everyone, PipeAccessRights.ReadWrite, AccessControlType.Allow));
            security.AddAccessRule(new PipeAccessRule(ChannelFixture.CurrentUser, PipeAccessRights.FullControl, AccessControlType.Allow));
        }

        return NamedPipeServerStreamAcl.Create(
            fixture.ShortPipeName, PipeDirection.In, 2, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, security);
    }

    // Scenario: LDAP-001/S-96 먼저 있던 파이프가 프로필과 다르면 그 인스턴스로 받지 않고 재시도 상태로 남는다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-96")]
    [InlineData("owner-excluded", "객체 소유자가 허용되지 않습니다 ({0})")]
    [InlineData("everyone-can-write", "객체 권한이 기대와 다릅니다 ({0})")]
    public async Task RunAsync_PreExistingPipeDiffersFromProfile_FailsCreateAndKeepsRetrying(string pipe, string errorFormat)
    {
        var fixture = new ChannelFixture();
        using var existing = PreCreate(fixture, everyoneCanWrite: pipe == "everyone-can-write");
        var waiting = existing.WaitForConnectionAsync();
        var profile = pipe == "owner-excluded"
            ? fixture.WithAccess(new ChannelAccessPolicy([ChannelFixture.CurrentUser], [ChannelFixture.System]))
            : fixture.TestProfile();
        var port = new NamedPipeEventPort(profile);

        var failure = Record.Exception(() => port.Create());

        Assert.NotNull(failure);
        Assert.True(
            failure is UnauthorizedAccessException || failure.Message == string.Format(System.Globalization.CultureInfo.InvariantCulture, errorFormat, fixture.Names.PipeName),
            $"예상하지 못한 오류: {failure.GetType().Name}: {failure.Message}");

        var observer = new CountingObserver();
        var server = new EventPipeServer(port, observer, TimeProvider.System);
        using var stop = new CancellationTokenSource();
        var run = server.RunAsync(stop.Token);
        using (var client = new NamedPipeClientStream(".", fixture.ShortPipeName, PipeDirection.Out))
        {
            client.Connect(5000);
            client.Write("{\"x\":1}\n"u8);
            client.Flush();
            await Task.Delay(1000);
        }

        Assert.Equal(PipeServerState.RetryWaiting, server.State);
        Assert.Equal(0, observer.Lines);
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        GC.KeepAlive(waiting);
    }

    // Scenario: LDAP-001/S-97 옛 클라이언트가 연결을 쥐고 있어도 접근 거부 없이 파이프를 다시 만든다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-97")]
    public async Task RunAsync_OldClientKeepsConnection_NewServerRecreatesPipeWithoutAccessDenied()
    {
        var fixture = new ChannelFixture();
        var port = new NamedPipeEventPort(fixture.TestProfile());
        var firstObserver = new CountingObserver();
        var first = new EventPipeServer(port, firstObserver, TimeProvider.System);
        using var firstStop = new CancellationTokenSource();
        var firstRun = first.RunAsync(firstStop.Token);
        var oldClient = new NamedPipeClientStream(".", fixture.ShortPipeName, PipeDirection.Out);
        oldClient.Connect(5000);
        Assert.True(SpinWait.SpinUntil(() => first.State == PipeServerState.Connected, TimeSpan.FromSeconds(5)));
        await firstStop.CancelAsync();
        await firstRun.WaitAsync(TimeSpan.FromSeconds(10));

        // 옛 클라이언트가 열려 있는 동안의 만들기 시도를 직접 본다.
        var duringOldClient = Record.Exception(() => port.Create().Dispose());
        var secondObserver = new CountingObserver();
        var second = new EventPipeServer(new NamedPipeEventPort(fixture.TestProfile()), secondObserver, TimeProvider.System);
        using var secondStop = new CancellationTokenSource();
        var secondRun = second.RunAsync(secondStop.Token);
        await Task.Delay(1500);
        var stateWhileOldClientOpen = second.State;
        await oldClient.DisposeAsync();
        using var newClient = new NamedPipeClientStream(".", fixture.ShortPipeName, PipeDirection.Out);
        newClient.Connect(15000);
        newClient.Write("{\"new\":1}\n"u8);
        newClient.Flush();
        var received = SpinWait.SpinUntil(() => secondObserver.Lines >= 1, TimeSpan.FromSeconds(15));
        await secondStop.CancelAsync();
        await secondRun.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Null(duringOldClient);
        Assert.True(received, "옛 클라이언트를 닫은 뒤 15초 안에 새 클라이언트의 줄을 받지 못했습니다");
        Assert.True(
            stateWhileOldClientOpen == PipeServerState.WaitingForConnection,
            $"옛 클라이언트가 열려 있는 동안 새 서버 상태는 {stateWhileOldClientOpen}, 직접 만들기 결과는 {duringOldClient?.GetType().Name ?? "성공"}입니다");
    }
}
