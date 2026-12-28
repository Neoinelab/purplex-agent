using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Integration.Tests.Support;

namespace Purplex.Agent.Integration.Tests;

public sealed class UnloadSignalIntegrationTests
{
    [Fact]
    [Trait("Scenario", "LDAP-002/S-30")]
    public void Prepare_PreviouslySignaledManualEvent_ClearsAndPreservesManualReset()
    {
        var fixture = new ChannelFixture();
        var name = fixture.Names.ChangeSignalName + "Unload";
        using var signal = new ManualUnloadSignal(name, fixture.TestProfile().Access);
        Assert.True(signal.IsSignaled());
        Assert.Null(signal.PrepareCleared());
        using var existing = EventWaitHandle.OpenExisting(name);
        existing.Set();
        Assert.True(signal.IsSignaled());

        Assert.Null(signal.PrepareCleared());

        Assert.False(signal.IsSignaled());
        Assert.False(existing.WaitOne(0));
        existing.Set();
        Assert.True(existing.WaitOne(0));
        Assert.True(existing.WaitOne(0));
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-31")]
    public void Prepare_DifferentExistingAcl_ReturnsFailureWithoutResetting()
    {
        var fixture = new ChannelFixture();
        var name = fixture.Names.ChangeSignalName + "Unload";
        using var first = new ManualUnloadSignal(name, fixture.TestProfile().Access);
        Assert.Null(first.PrepareCleared());
        var wrong = fixture.TestProfile().Access with { FullControl = [ChannelFixture.CurrentUser, ChannelFixture.System] };
        using var second = new ManualUnloadSignal(name, wrong);

        var failure = second.PrepareCleared();

        Assert.Equal($"객체 권한이 기대와 다릅니다 ({name})", failure);
    }
}
