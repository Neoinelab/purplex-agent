using System.Text;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Startup;

public sealed class RpcLoadIdentityTests
{
    // Scenario: RPC-002/S-68 PID 재사용은 생성 시각으로 구분한다
    [Theory]
    [Trait("Scenario", "RPC-002/S-68")]
    [InlineData(2L)]
    [InlineData(null)]
    public void Run_OpenedHandleHasDifferentOrUnknownCreationTime_DoesNotChangeMemory(long? actualCreation)
    {
        var port = new RecordingLoadPort { CreationTime = actualCreation };
        var request = new InjectionRequest(42, @"C:\보호\purplex-rpc.dll") { CreationTime = 1 };

        var result = new LibraryLoadAttempt(port).Run(request);

        Assert.False(result.Succeeded);
        Assert.Null(port.WrittenBytes);
        Assert.DoesNotContain(AttemptSteps.Allocate, port.Calls);
        Assert.Equal([10L], port.Closed);
    }

    // Scenario: RPC-002/S-69 RPC 시도는 공용 주입 순서와 자원 정리를 따른다
    [Fact]
    [Trait("Scenario", "RPC-002/S-69")]
    public void Run_RpcDllLoadConfirmed_WritesCompleteUnicodePathAndReleasesMemory()
    {
        var port = new RecordingLoadPort { LoadedFileName = "PURPLEX-RPC.DLL" };
        var request = new InjectionRequest(42, @"C:\보호\purplex-rpc.dll") { CreationTime = 1 };

        var result = new LibraryLoadAttempt(port).Run(request);

        Assert.True(result.Succeeded);
        Assert.Equal(Encoding.Unicode.GetBytes(request.DllPath + '\0'), port.WrittenBytes);
        Assert.Contains("메모리 해제", port.Calls);
        Assert.Equal([30L, 10L], port.Closed);
        Assert.Single(port.Calls, call => call == AttemptSteps.CreateThread);
    }

    // Scenario: RPC-002/S-69 RPC 시도는 공용 주입 순서와 자원 정리를 따른다
    [Theory]
    [Trait("Scenario", "RPC-002/S-69")]
    [InlineData(WaitOutcome.TimedOut)]
    [InlineData(WaitOutcome.Failed)]
    public void Run_RpcThreadCompletionUnknown_KeepsRemotePath(WaitOutcome outcome)
    {
        var port = new RecordingLoadPort { LoadedFileName = "purplex-rpc.dll", Wait = outcome };
        var request = new InjectionRequest(42, @"C:\보호\purplex-rpc.dll") { CreationTime = 1 };

        var result = new LibraryLoadAttempt(port).Run(request);

        Assert.False(result.Succeeded);
        Assert.False(result.IsCertainFailure);
        Assert.DoesNotContain("메모리 해제", port.Calls);
        Assert.Equal([30L, 10L], port.Closed);
        Assert.Single(port.Calls, call => call == AttemptSteps.CreateThread);
    }
}
