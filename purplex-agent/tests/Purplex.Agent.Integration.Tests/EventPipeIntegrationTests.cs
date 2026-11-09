using System.IO.Pipes;
using System.Security.AccessControl;
using System.Text;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Integration.Tests.Support;

namespace Purplex.Agent.Integration.Tests;

/// <summary>실제 named pipe로 줄을 받는 서버와 파이프 권한을 확인한다.</summary>
public sealed class EventPipeIntegrationTests
{
    private sealed class RecordingObserver : IPipeServerObserver
    {
        private readonly object _gate = new();
        private readonly List<byte[]> _lines = [];
        private readonly List<bool> _connections = [];

        public IReadOnlyList<byte[]> Lines
        {
            get
            {
                lock (_gate)
                {
                    return [.. _lines];
                }
            }
        }

        public IReadOnlyList<bool> Connections
        {
            get
            {
                lock (_gate)
                {
                    return [.. _connections];
                }
            }
        }

        public void LineReceived(ReadOnlyMemory<byte> line)
        {
            lock (_gate)
            {
                _lines.Add(line.ToArray());
            }
        }

        public void ConnectionChanged(bool connected)
        {
            lock (_gate)
            {
                _connections.Add(connected);
            }
        }
    }

    private static NamedPipeClientStream Connect(ChannelFixture fixture)
    {
        var client = new NamedPipeClientStream(".", fixture.ShortPipeName, PipeDirection.Out);
        client.Connect(5000);
        return client;
    }

    private static bool WaitUntil(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(5));

    // Scenario: LDAP-001/S-84 실제 파이프로 줄을 받는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-84")]
    public async Task RunAsync_ClientSendsSampleInTwoWrites_ServerReceivesOneLineEqualToSample()
    {
        var fixture = new ChannelFixture();
        var observer = new RecordingObserver();
        var server = new EventPipeServer(new NamedPipeEventPort(fixture.TestProfile()), observer, TimeProvider.System);
        using var stop = new CancellationTokenSource();
        var run = server.RunAsync(stop.Token);
        var sample = File.ReadAllBytes(ContractSamples.PathOf("ldap-event/search-blocked.jsonl"));

        using (var client = Connect(fixture))
        {
            client.Write(sample, 0, sample.Length / 2);
            client.Flush();
            await Task.Delay(100);
            client.Write(sample, sample.Length / 2, sample.Length - (sample.Length / 2));
            client.Flush();
            Assert.True(WaitUntil(() => observer.Lines.Count >= 1));
        }

        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Single(observer.Lines);
        Assert.Equal(ContractSamples.ReadText("ldap-event/search-blocked.jsonl"), Encoding.UTF8.GetString(observer.Lines[0]));
    }

    // Scenario: LDAP-001/S-85 연결이 끊기면 새 클라이언트를 받는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-85")]
    public async Task RunAsync_ClientDisconnects_AcceptsNewClientAndReportsConnectionChanges()
    {
        var fixture = new ChannelFixture();
        var observer = new RecordingObserver();
        var server = new EventPipeServer(new NamedPipeEventPort(fixture.TestProfile()), observer, TimeProvider.System);
        using var stop = new CancellationTokenSource();
        var run = server.RunAsync(stop.Token);

        using (var first = Connect(fixture))
        {
            first.Write("{\"one\":1}\n"u8);
            first.Flush();
            Assert.True(WaitUntil(() => observer.Lines.Count >= 1));
        }

        Assert.True(WaitUntil(() => observer.Connections.Count >= 2));
        using (var second = Connect(fixture))
        {
            second.Write("{\"two\":2}\n"u8);
            second.Flush();
            Assert.True(WaitUntil(() => observer.Lines.Count >= 2));
            Assert.Equal([true, false, true], observer.Connections.Take(3));
        }

        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(2, observer.Lines.Count);
    }

    // Scenario: LDAP-001/S-86 파이프의 권한을 확인한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-86")]
    public void Create_ProductionAcl_DeniesCurrentAccountClientAndLeavesSingleSystemAce()
    {
        var fixture = new ChannelFixture();
        using var listener = Assert.IsType<NamedPipeEventListener>(new NamedPipeEventPort(fixture.ProductionAclProfile()).Create());

        using var client = new NamedPipeClientStream(".", fixture.ShortPipeName, PipeDirection.Out);
        Assert.Throws<UnauthorizedAccessException>(() => client.Connect(2000));

        var descriptor = KernelNative.ReadSecurity(listener.Handle.DangerousGetHandle());
        Assert.NotNull(descriptor.DiscretionaryAcl);
        var ace = Assert.IsType<CommonAce>(Assert.Single(descriptor.DiscretionaryAcl));
        Assert.Equal(ChannelFixture.System, ace.SecurityIdentifier);
    }

    // Scenario: LDAP-001/S-86 파이프의 권한을 확인한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-86")]
    public void Create_OwnerNotAllowed_ClosesHandleAndReportsOwnerError()
    {
        var fixture = new ChannelFixture();
        var profile = fixture.WithAccess(new ChannelAccessPolicy([ChannelFixture.CurrentUser], [ChannelFixture.System]));

        var failure = Assert.Throws<ChannelOpenException>(() => new NamedPipeEventPort(profile).Create());

        Assert.Equal($"객체 소유자가 허용되지 않습니다 ({fixture.Names.PipeName})", failure.Message);
        using var client = new NamedPipeClientStream(".", fixture.ShortPipeName, PipeDirection.Out);
        Assert.Throws<TimeoutException>(() => client.Connect(500));
    }
}
