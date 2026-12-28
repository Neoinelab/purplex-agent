using System.IO.MemoryMappedFiles;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Communication.Pipes;
using Purplex.Agent.Communication.SharedMemory;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Integration.Tests.Support;

namespace Purplex.Agent.Integration.Tests;

/// <summary>
/// 실제 RPC 공유 메모리·변경 알림·named pipe의 권한과 전달(RPC-001 10절). 현재 계정은 SYSTEM이 아니고 관리자 권한 없이 돈다.
/// 계약: <c>NamedPipeRpcPort(ChannelProfile)</c>의 <c>Create(pipeName, maxInstances)</c>가 <c>NamedPipeRpcListener</c>(<c>SafeHandle Handle</c>)를 돌려준다.
/// </summary>
public sealed class RpcChannelIntegrationTests
{
    private const uint Synchronize = 0x00100000;
    private const uint FileWriteData = 0x0002;
    private const uint EventModifyState = 0x0002;

    private static readonly SharedRuleSlotSettings Slot = new(1, 8192);
    private static readonly byte[] B21 = Encoding.UTF8.GetBytes(ContractSamples.ReadText("rules/appendix-b/b2-1.canonical.json"));

    // Scenario: RPC-001/S-58 운영 프로필 권한의 RPC 객체는 현재 사용자가 열 수 없다
    [Theory]
    [Trait("Scenario", "RPC-001/S-58")]
    [InlineData("memory", 0x00020004)]
    [InlineData("signal", 0x00120000)]
    [InlineData("pipe", 0x00120082)]
    public void Open_ProductionAclRpcObject_DeniesCurrentUserAndLeavesExactAces(string target, int mask)
    {
        var fixture = new RpcChannelFixture();
        var profile = fixture.ProductionAclProfile();
        using var writer = target == "pipe" ? null : SharedRuleWriter.Open(profile, Slot);
        using var listener = target == "pipe" ? new NamedPipeRpcPort(profile).Create(profile.Names.PipeName, 3) as NamedPipeRpcListener : null;

        var handle = target switch
        {
            "memory" => Denied(() => MemoryMappedFile.OpenExisting(fixture.Names.MemoryName, MemoryMappedFileRights.Read), writer!.MemoryHandle),
            "signal" => Denied(() => KernelNative.OpenEventWithAccess(fixture.Names.ChangeSignalName, Synchronize), writer!.SignalHandle),
            _ => Denied(() => OpenPipeForWriteData(fixture), listener!.Handle),
        };

        var descriptor = KernelNative.ReadSecurity(handle.DangerousGetHandle());
        Assert.NotNull(descriptor.DiscretionaryAcl);
        Assert.True(descriptor.ControlFlags.HasFlag(ControlFlags.DiscretionaryAclProtected));
        var aces = descriptor.DiscretionaryAcl.Cast<CommonAce>().ToList();
        Assert.All(aces, ace => Assert.Equal(AceQualifier.AccessAllowed, ace.AceQualifier));
        Assert.Equal(0xF0000, Assert.Single(aces, ace => ace.SecurityIdentifier == RpcChannelFixture.System).AccessMask & 0xF0000);
        Assert.Equal(
            [mask, mask],
            aces.Where(ace => ace.SecurityIdentifier != RpcChannelFixture.System).Select(ace => ace.AccessMask));
        Assert.Equal(3, aces.Count);
    }

    // Scenario: RPC-001/S-59 시험 프로필의 읽기 주체는 읽기만 하고 파이프 인스턴스를 만들 수 없다
    [Theory]
    [Trait("Scenario", "RPC-001/S-59")]
    [InlineData("memory-read", true)]
    [InlineData("memory-write", false)]
    [InlineData("signal-wait", true)]
    [InlineData("signal-set", false)]
    [InlineData("pipe-write-data", true)]
    [InlineData("pipe-generic-write", false)]
    [InlineData("pipe-new-server", false)]
    public void Open_ReaderProfile_AllowsReadingButNotWritingOrCreatingPipeInstances(string access, bool allowed)
    {
        var fixture = new RpcChannelFixture();
        var profile = fixture.ReaderProfile();
        using var writer = access.StartsWith("pipe", StringComparison.Ordinal) ? null : SharedRuleWriter.Open(profile, Slot);
        using var listener = access.StartsWith("pipe", StringComparison.Ordinal) ? new NamedPipeRpcPort(profile).Create(profile.Names.PipeName, 3) : null;

        var attempt = () => Attempt(access, fixture);

        if (allowed)
        {
            attempt().Dispose();
        }
        else
        {
            Assert.Throws<UnauthorizedAccessException>(() => attempt().Dispose());
        }

        GC.KeepAlive(writer);
        GC.KeepAlive(listener);
    }

    // Scenario: RPC-001/S-60 읽기 ACE의 권한이 더 넓은 먼저 있던 객체에는 쓰지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-60")]
    public void OpenAndWrite_PreExistingMemoryWithWiderReaderAce_RefusesAndLeavesHeaderUntouched()
    {
        var fixture = new RpcChannelFixture();
        var sddl = $"D:P(A;;GA;;;SY)(A;;0x20006;;;{RpcChannelFixture.CurrentUser.Value})";
        var raw = KernelNative.CreateMappingWithSddl(fixture.Names.MemoryName, 2097280, sddl);
        try
        {
            using var snapshot = new SharedMemoryReader(fixture.Names.MemoryName);
            var before = snapshot.Snapshot(256);

            var error = OpenAndWriteError(fixture.ReaderProfile());

            Assert.Equal($"객체 권한이 기대와 다릅니다 ({fixture.Names.MemoryName})", error);
            Assert.Equal(before, snapshot.Snapshot(256));
        }
        finally
        {
            KernelNative.Close(raw);
        }
    }

    // Scenario: RPC-001/S-61 RPC 파이프 서버 여러 개가 동시에 연결을 받고 연결 PID로 줄을 확인한다
    [Fact]
    [Trait("Scenario", "RPC-001/S-61")]
    public async Task Run_ThreeClientsAtOnce_ReceivesSixIntactLinesCountsThreeMismatchesAndRefusesFourth()
    {
        var fixture = new RpcChannelFixture();
        var log = new ListAgentLog();
        var intake = new RpcEventIntake(new RpcEventLineReader(log), new RpcIntakeLimits(1000, 1024), new RpcLogGate(TimeProvider.System, log));
        var profile = fixture.OwnerProfile();
        var servers = new RpcPipeServers(
            new NamedPipeRpcPort(profile),
            intake,
            new RpcPipeServerOptions { Profile = profile, MaxInstances = 3, Clock = TimeProvider.System, Log = log, CapacityLog = log });
        using var stop = new CancellationTokenSource();
        var run = servers.RunAsync(stop.Token);
        var own = (uint)Environment.ProcessId;

        var clients = Enumerable.Range(0, 3).Select(_ => ConnectClient(fixture)).ToList();
        await Task.WhenAll(clients.Select(client => SendThreeLinesAsync(client, own)));
        var received = SpinWait.SpinUntil(() => intake.ReceiveCount >= 6, TimeSpan.FromSeconds(10));
        using var fourth = new NamedPipeClientStream(".", fixture.ShortPipeName, PipeDirection.Out);

        Assert.True(received);
        Assert.Equal(6, intake.ReceiveCount);
        Assert.Equal(3, intake.FailedCount);
        Assert.Throws<TimeoutException>(() => fourth.Connect(500));
        clients.ForEach(client => client.Dispose());
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
    }

    // Scenario: RPC-001/S-62 실제 RPC 공유 메모리로 문서가 1초 안에 전달된다
    [Fact]
    [Trait("Scenario", "RPC-001/S-62")]
    public async Task Write_B21Document_ReaderSeesSignalAndDocumentWithinOneSecond()
    {
        var fixture = new RpcChannelFixture();
        using var writer = SharedRuleWriter.Open(fixture.ReaderProfile(), Slot);
        using var signal = KernelNative.OpenEventWithAccess(fixture.Names.ChangeSignalName, Synchronize);
        using var reader = new SharedMemoryReader(fixture.Names.MemoryName);
        var seen = Task.Run(() => signal.WaitOne(TimeSpan.FromSeconds(10)) ? reader.Read(0) : null);
        await Task.Delay(200);

        var result = writer.Write(B21);
        var outcome = await seen.WaitAsync(TimeSpan.FromSeconds(1));

        Assert.True(result.Succeeded);
        Assert.NotNull(outcome);
        Assert.Equal(SharedMemoryReader.Kind.Document, outcome.Kind);
        Assert.Equal(1UL, outcome.Sequence);
        Assert.Equal(B21, outcome.Document);
    }

    private static System.Runtime.InteropServices.SafeHandle Denied(Func<IDisposable> open, System.Runtime.InteropServices.SafeHandle owner)
    {
        Assert.Throws<UnauthorizedAccessException>(() => open().Dispose());
        return owner;
    }

    private static NamedPipeClientStream OpenPipeForWriteData(RpcChannelFixture fixture)
    {
        // FILE_WRITE_DATA | SYNCHRONIZE만 요청한다. 일반 쓰기 권한은 파이프 인스턴스 만들기까지 요청해 읽기 주체에게 거부된다(BR-8).
        var client = KernelNative.OpenPipeWithAccess(fixture.Names.PipeName, FileWriteData | Synchronize);
        return client;
    }

    private static IDisposable Attempt(string access, RpcChannelFixture fixture) => access switch
    {
        "memory-read" => MemoryMappedFile.OpenExisting(fixture.Names.MemoryName, MemoryMappedFileRights.Read),
        "memory-write" => MemoryMappedFile.OpenExisting(fixture.Names.MemoryName, MemoryMappedFileRights.ReadWrite),
        "signal-wait" => KernelNative.OpenEventWithAccess(fixture.Names.ChangeSignalName, Synchronize),
        "signal-set" => KernelNative.OpenEventWithAccess(fixture.Names.ChangeSignalName, EventModifyState),
        "pipe-write-data" => OpenPipeForWriteData(fixture),
        "pipe-generic-write" => ConnectGenericWrite(fixture),
        _ => new NamedPipeServerStream(fixture.ShortPipeName, PipeDirection.In, 3, PipeTransmissionMode.Byte, PipeOptions.Asynchronous),
    };

    private static NamedPipeClientStream ConnectGenericWrite(RpcChannelFixture fixture)
    {
        var client = new NamedPipeClientStream(".", fixture.ShortPipeName, PipeDirection.Out);
        client.Connect(2000);
        return client;
    }

    private static NamedPipeClientStream ConnectClient(RpcChannelFixture fixture)
    {
        var client = new NamedPipeClientStream(".", fixture.ShortPipeName, PipeDirection.Out);
        client.Connect(5000);
        return client;
    }

    private static async Task SendThreeLinesAsync(NamedPipeClientStream client, uint ownProcessId)
    {
        foreach (var processId in new[] { ownProcessId, ownProcessId, ownProcessId + 1 })
        {
            var line = RpcEvents.CallLine(processId);
            await client.WriteAsync(line);
            await client.WriteAsync("\n"u8.ToArray());
        }

        await client.FlushAsync();
    }

    private static string? OpenAndWriteError(ChannelProfile profile)
    {
        try
        {
            using var writer = SharedRuleWriter.Open(profile, Slot);
            return writer.Write(B21).Error;
        }
        catch (ChannelOpenException failure)
        {
            return failure.Message;
        }
    }
}
