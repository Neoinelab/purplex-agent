using System.IO.MemoryMappedFiles;
using System.Security.AccessControl;
using System.Text;
using System.Text.RegularExpressions;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.SharedMemory;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Integration.Tests.Support;

namespace Purplex.Agent.Integration.Tests;

/// <summary>운영 프로필 권한과 먼저 있던 객체 처리를 실제 Windows 객체로 확인한다. SYSTEM이 아닌 계정으로 돌기 때문에 "접근 거부"를 그대로 볼 수 있다.</summary>
public sealed partial class ChannelSecurityIntegrationTests : IDisposable
{
    private static readonly SharedRuleSlotSettings Slot = new(1, 65536);
    private static readonly byte[] DocumentA = Encoding.UTF8.GetBytes("{\"doc\":\"A\"}");

    private readonly List<nint> _rawHandles = [];
    private readonly List<IDisposable> _held = [];

    public void Dispose()
    {
        foreach (var handle in _rawHandles)
        {
            KernelNative.Close(handle);
        }

        foreach (var item in _held)
        {
            item.Dispose();
        }
    }

    [GeneratedRegex(@"^객체를 열지 못했습니다 \(.+, 오류 \d+\)$")]
    private static partial Regex OpenFailureText();

    // Scenario: LDAP-001/S-82 운영 프로필의 객체는 SYSTEM만 쓸 수 있다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-82")]
    [InlineData("memory")]
    [InlineData("signal")]
    public void Open_ProductionAcl_DeniesCurrentAccountAndLeavesSingleSystemAce(string target)
    {
        var fixture = new ChannelFixture();
        using var writer = SharedRuleWriter.Open(fixture.ProductionAclProfile(), Slot);

        if (target == "memory")
        {
            Assert.Throws<UnauthorizedAccessException>(() => MemoryMappedFile.OpenExisting(fixture.Names.MemoryName, MemoryMappedFileRights.Read));
        }
        else
        {
            Assert.Throws<UnauthorizedAccessException>(() => EventWaitHandle.OpenExisting(fixture.Names.ChangeSignalName));
        }

        var handle = target == "memory" ? writer.MemoryHandle : writer.SignalHandle;
        var descriptor = KernelNative.ReadSecurity(handle.DangerousGetHandle());
        Assert.NotNull(descriptor.DiscretionaryAcl);
        Assert.True(descriptor.ControlFlags.HasFlag(ControlFlags.DiscretionaryAclProtected));
        var ace = Assert.IsType<CommonAce>(Assert.Single(descriptor.DiscretionaryAcl));
        Assert.Equal(AceQualifier.AccessAllowed, ace.AceQualifier);
        Assert.Equal(ChannelFixture.System, ace.SecurityIdentifier);
        Assert.Equal(0xF0000, ace.AccessMask & 0xF0000);
    }

    // Scenario: LDAP-001/S-83 먼저 있던 객체가 프로필과 다르면 쓰지 않는다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-83")]
    [InlineData("owner-not-allowed", "객체 소유자가 허용되지 않습니다 ({0})")]
    [InlineData("everyone-can-write", "객체 권한이 기대와 다릅니다 ({0})")]
    [InlineData("null-dacl", "객체 권한이 기대와 다릅니다 ({0})")]
    [InlineData("small-size", "공유 메모리 크기가 작습니다 ({0})")]
    [InlineData("foreign-header", "공유 메모리 형식이 다릅니다 ({0})")]
    public void OpenAndWrite_PreExistingObjectDiffersFromProfile_RefusesAndLeavesContentUntouched(string state, string errorFormat)
    {
        var fixture = new ChannelFixture();
        var attempt = fixture.TestProfile();
        PreCreate(fixture, state, ref attempt);
        using var snapshotReader = new SharedMemoryReader(fixture.Names.MemoryName);
        var before = snapshotReader.Snapshot(256);

        var error = OpenAndWriteError(attempt);

        Assert.Equal(string.Format(System.Globalization.CultureInfo.InvariantCulture, errorFormat, fixture.Names.MemoryName), error);
        Assert.Equal(before, snapshotReader.Snapshot(256));
    }

    // Scenario: LDAP-001/S-83 먼저 있던 객체가 프로필과 다르면 쓰지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-83")]
    public void OpenAndWrite_SameNameEventObject_ReportsOpenFailureWithOsErrorCode()
    {
        var fixture = new ChannelFixture();
        _held.Add(new EventWaitHandle(false, EventResetMode.AutoReset, fixture.Names.MemoryName));

        var error = OpenAndWriteError(fixture.TestProfile());

        Assert.Matches(OpenFailureText(), error);
    }

    private static string? OpenAndWriteError(ChannelProfile profile)
    {
        try
        {
            using var writer = SharedRuleWriter.Open(profile, Slot);
            return writer.Write(DocumentA).Error;
        }
        catch (ChannelOpenException failure)
        {
            return failure.Message;
        }
    }

    private void PreCreate(ChannelFixture fixture, string state, ref ChannelProfile attempt)
    {
        var userSddl = $"D:P(A;;GA;;;{ChannelFixture.CurrentUser.Value})";
        switch (state)
        {
            case "owner-not-allowed":
                _held.Add(SharedRuleWriter.Open(fixture.TestProfile(), Slot));
                attempt = fixture.WithAccess(new ChannelAccessPolicy([ChannelFixture.CurrentUser], [ChannelFixture.System]));
                break;
            case "everyone-can-write":
                _held.Add(SharedRuleWriter.Open(fixture.WithAccess(new ChannelAccessPolicy([ChannelFixture.Everyone], [ChannelFixture.CurrentUser, ChannelFixture.Administrators])), Slot));
                break;
            case "null-dacl":
                _rawHandles.Add(KernelNative.CreateMappingWithSddl(fixture.Names.MemoryName, 2097280, "D:NO_ACCESS_CONTROL"));
                break;
            case "small-size":
                _rawHandles.Add(KernelNative.CreateMappingWithSddl(fixture.Names.MemoryName, 4096, userSddl));
                break;
            default:
                _held.Add(SharedRuleWriter.Open(fixture.TestProfile(), Slot));
                using (var file = MemoryMappedFile.OpenExisting(fixture.Names.MemoryName, MemoryMappedFileRights.ReadWrite))
                using (var view = file.CreateViewAccessor(0, 16, MemoryMappedFileAccess.ReadWrite))
                {
                    view.WriteArray(0, "XXRULMEM"u8.ToArray(), 0, 8);
                }

                break;
        }
    }
}
