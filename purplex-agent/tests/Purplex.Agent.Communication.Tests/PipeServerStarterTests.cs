using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Communication.Tests;

/// <summary>
/// 파이프 서버 시작기의 "첫 만들기 성공" 판단(BR-27의 3단계, BR-30). 계약: <c>PipeServerStarter.StartAsync</c>는 파이프의 첫 만들기가 성공해
/// 연결을 기다리는 상태가 되었을 때만 true를 돌려준다. 만들기가 실패해 재시도를 기다리거나 서버가 예상 못 한 예외로 멈췄으면 false다.
/// 한 번 멈춘 시작기는 다시 시작하지 않는다(BR-59).
/// </summary>
public sealed class PipeServerStarterTests
{
    private sealed class ScriptedPort : IEventPipePort
    {
        private readonly Func<IEventPipeListener> _create;

        public ScriptedPort(Func<IEventPipeListener> create)
        {
            _create = create;
        }

        public int Calls { get; private set; }

        public IEventPipeListener Create()
        {
            Calls++;
            return _create();
        }
    }

    private sealed class IdleListener : IEventPipeListener
    {
        public Task WaitForConnectionAsync(CancellationToken cancellationToken) => Task.Delay(Timeout.Infinite, cancellationToken);

        public Task<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => Task.FromResult(0);

        public void Disconnect()
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class SilentObserver : IPipeServerObserver
    {
        public void LineReceived(ReadOnlyMemory<byte> line)
        {
        }

        public void ConnectionChanged(bool connected)
        {
        }
    }

    private static PipeServerStarter StarterOver(ScriptedPort port) =>
        new(new EventPipeServer(port, new SilentObserver(), new ManualTimeProvider()));

    // Scenario: LDAP-002/S-28 준비 단계가 실패해도 나머지를 계속하고 주입하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-28")]
    public async Task StartAsync_FirstCreateSucceeds_ReturnsTrue()
    {
        var port = new ScriptedPort(() => new IdleListener());
        using var starter = StarterOver(port);

        var created = await starter.StartAsync(CancellationToken.None);

        Assert.True(created);
        await starter.StopAsync();
    }

    // Scenario: LDAP-002/S-28 준비 단계가 실패해도 나머지를 계속하고 주입하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-28")]
    public async Task StartAsync_FirstCreateFailsWithIoException_ReturnsFalseAndKeepsRetrying()
    {
        var port = new ScriptedPort(() => throw new IOException("파이프 만들기 실패 흉내"));
        using var starter = StarterOver(port);

        var created = await starter.StartAsync(CancellationToken.None);

        Assert.False(created);
        Assert.Equal(1, port.Calls);
        await starter.StopAsync();
    }

    // Scenario: LDAP-002/S-28 준비 단계가 실패해도 나머지를 계속하고 주입하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-28")]
    public async Task StartAsync_ServerStopsOnUnexpectedException_ReturnsFalse()
    {
        var port = new ScriptedPort(() => throw new InvalidOperationException("예상 못 한 만들기 실패 흉내"));
        using var starter = StarterOver(port);

        var created = await starter.StartAsync(CancellationToken.None);

        Assert.False(created);
    }

    // Scenario: LDAP-002/S-58 중지하면 대기를 끝내고 사유를 켜지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-58")]
    public async Task StartAsync_AfterStop_DoesNotCreateAnotherPipe()
    {
        var port = new ScriptedPort(() => new IdleListener());
        using var starter = StarterOver(port);
        await starter.StartAsync(CancellationToken.None);
        await starter.StopAsync();
        var callsAfterStop = port.Calls;

        var created = await starter.StartAsync(CancellationToken.None);

        Assert.False(created);
        Assert.Equal(callsAfterStop, port.Calls);
    }
}
