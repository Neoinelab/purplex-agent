using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>이벤트는 자기 채널의 WAL 폴더에만 들어간다(PIPE-001 BR-10).</summary>
public sealed class WalChannelTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    // Scenario: PIPE-001/S-23 LDAP과 RPC 이벤트는 각자의 폴더에 들어간다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-23")]
    public async Task Run_MixedRetryableEvents_EachChannelWritesOwnFolder()
    {
        await using var rig = new ConsumerRig(_temp, clock => new RecordingTransport(clock)
        {
            Behavior = (_, _, _) => Task.FromResult(SendResult.Retryable("연결할 Collector가 없습니다")),
        });
        rig.Enqueue(WalSamples.Ldap("L1"), WalSamples.Rpc("R1"), WalSamples.Rpc("R2"), WalSamples.Ldap("L2"), WalSamples.Rpc("R3"));

        rig.Start();
        Assert.True(rig.WaitForReceived(5));
        rig.Ldap.PumpUntil(() => rig.Ldap.Wal.PendingCount == 2 && rig.Rpc.Wal.PendingCount == 3);

        var ldap = WalSamples.Documents(rig.Ldap.Folder);
        var rpc = WalSamples.Documents(rig.Rpc.Folder);
        Assert.Equal(["L1", "L2"], WalSamples.NamesIn(ldap));
        Assert.All(ldap, document => Assert.Equal("ldap", document.GetProperty("channel").GetString()));
        Assert.Equal(["R1", "R2", "R3"], WalSamples.NamesIn(rpc));
        Assert.All(rpc, document => Assert.Equal("rpc", document.GetProperty("channel").GetString()));
    }
}
