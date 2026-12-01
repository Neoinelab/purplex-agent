using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

public sealed class RpcInjectionStartFeature
{
    // Scenario: RPC-002/S-60 통로 준비 뒤 주입과 지연 조사를 시작한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-60")]
    public async Task Start_ReadyChannels_StartsNotificationsAndInjectionBeforeFirstProbe()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        rig.Processes.Add(101, "svc101.exe", ProbeSamples.Missing());
        // When
        await rig.StartAsync();
        Assert.True(StartPathRig.WaitUntil(() => rig.Attempt.Requests.Length == 1));
        // Then
        Assert.Single(rig.RpcWriter.Documents);
        Assert.Equal(1, rig.RpcPipe.Starts);
        Assert.Equal(1, rig.Notifications.Starts);
        Assert.Equal(101, Assert.Single(rig.Attempt.Requests).ProcessId);
        Assert.Equal(1, rig.Processes.InjectionStartedLists);
        Assert.Null(rig.Get<InjectionProbeCache>().Latest);
    }

    // Scenario: RPC-002/S-61 안전 잠금이 거절하면 주입과 알림을 시작하지 않는다
    [Theory]
    [Trait("Scenario", "RPC-002/S-61")]
    [InlineData("Ldap", true, "SYSTEM")]
    [InlineData("Rpc", false, "SYSTEM")]
    [InlineData("Rpc", true, "NETWORK SERVICE")]
    public async Task Start_GuardRefusesRpc_DoesNotTouchRpcDiscovery(string mode, bool isService, string account)
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = mode, IsService = isService, Account = account });
        rig.Processes.Add(101, "svc101.exe", ProbeSamples.Missing());
        // When
        await rig.StartAsync();
        rig.WaitForPaths();
        rig.StopAndMeasure();
        // Then
        Assert.Equal(0, rig.Notifications.Starts);
        Assert.Equal(0, rig.Processes.InjectionStartedLists);
        Assert.DoesNotContain(rig.Attempt.Requests, request => request.ProcessId == 101);
    }

    // Scenario: RPC-002/S-70 통로 실패 뒤 복구되면 미시도 대상을 확인한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-70")]
    public async Task Start_InitialWriteFails_RetriesWithoutEditingAndThenInjects()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", RealLoops = true });
        rig.RpcWriter.FailNext("공유 메모리를 아직 열 수 없습니다");
        rig.Processes.Add(101, "svc101.exe", ProbeSamples.Missing());
        await rig.StartAsync();
        Assert.True(StartPathRig.WaitUntil(() => rig.RpcWriter.Calls == 1 && rig.Clock.ActiveTimerCount > 0));
        Assert.Equal(0, rig.Notifications.Starts);
        Assert.Empty(rig.Attempt.Requests);
        // When
        rig.Clock.Advance(TimeSpan.FromSeconds(10));
        Assert.True(StartPathRig.WaitUntil(() => rig.Attempt.Requests.Length == 1));
        // Then
        Assert.Single(rig.RpcWriter.Documents);
        Assert.Equal(101, Assert.Single(rig.Attempt.Requests).ProcessId);
        Assert.Equal(1, rig.Notifications.Starts);
    }

    // Scenario: RPC-002/S-70 통로 실패 뒤 복구되면 미시도 대상을 확인한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-70")]
    public async Task Start_FirstPipeUnavailable_WaitsForCreationWithoutWaitingForConnection()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        rig.RpcPipe.CanCreate = false;
        rig.Processes.Add(101, "svc101.exe", ProbeSamples.Missing());
        await rig.StartAsync();
        Assert.True(StartPathRig.WaitUntil(() => rig.RpcPipe.Starts == 1 && rig.Clock.ActiveTimerCount > 0));
        Assert.Empty(rig.Attempt.Requests);
        // When
        rig.RpcPipe.CanCreate = true;
        rig.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(StartPathRig.WaitUntil(() => rig.Attempt.Requests.Length == 1));
        // Then
        Assert.Equal(101, Assert.Single(rig.Attempt.Requests).ProcessId);
        Assert.Equal(1, rig.Notifications.Starts);
    }

    // Scenario: RPC-002/S-70 통로 실패 뒤 복구되면 미시도 대상을 확인한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-70")]
    public async Task Start_NewDocumentWrittenBeforeRetry_DoesNotOverwriteItWithStartupSelection()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", RealLoops = true });
        rig.RpcWriter.FailNext("첫 쓰기 실패");
        await rig.StartAsync();
        Assert.True(StartPathRig.WaitUntil(() => rig.RpcWriter.Calls == 1 && rig.Clock.ActiveTimerCount > 0));
        var edited = new RuleFileContent(System.Text.Encoding.UTF8.GetBytes("GOOD-new-document"), rig.Clock.GetUtcNow());
        var expected = rig.Get<RpcDocumentFactory>().Create(edited).Document!.Bytes.ToArray();
        Assert.True(rig.Get<RpcRuleApplier>().Apply(edited, ApplyOrigin.OperatorEdit).Applied);
        // When
        rig.Clock.Advance(TimeSpan.FromSeconds(10));
        // Then
        Assert.Equal(expected, Assert.Single(rig.RpcWriter.Documents).Bytes);
        Assert.Equal(2, rig.RpcWriter.Calls);
    }

    // Scenario: RPC-002/S-77 조사를 꺼도 전체 조회와 새 프로세스 알림은 동작한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-77")]
    public async Task Start_ProbeDisabled_StillInjectsInitialAndNewProcess()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", ProbeIntervalSec = 0 });
        rig.Processes.Add(101, "svc101.exe", ProbeSamples.Missing());
        await rig.StartAsync();
        Assert.True(StartPathRig.WaitUntil(() => rig.Attempt.Requests.Length == 1));
        rig.Processes.Add(102, "svc102.exe", ProbeSamples.Missing());
        // When
        rig.Notifications.Publish(102);
        Assert.True(StartPathRig.WaitUntil(() => rig.Attempt.Requests.Length == 2));
        rig.Clock.Advance(TimeSpan.FromMinutes(2));
        // Then
        Assert.Equal([101, 102], rig.Attempt.Requests.Select(request => request.ProcessId));
        Assert.Equal(1, rig.Processes.InjectionStartedLists);
        Assert.Null(rig.Get<InjectionProbeCache>().Latest);
    }

    // Scenario: RPC-002/S-66 늦게 RPC 모듈을 불러온 프로세스에 첫 주입을 한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-66")]
    public async Task Probe_RpcRuntimeLoadedAfterInitialSweep_OffersFirstInjectionAfterRecordingResult()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc" });
        rig.Processes.Add(101, "svc101.exe", ProbeSamples.Readable("ntdll.dll"));
        await rig.StartAsync();
        Assert.True(StartPathRig.WaitUntil(() => rig.Processes.DetailReads == 1 && rig.Clock.ActiveTimerCount > 0));
        Assert.Empty(rig.Attempt.Requests);
        rig.Processes.Clear();
        rig.Processes.Add(101, "svc101.exe", ProbeSamples.Missing());
        // When
        rig.Clock.Advance(TimeSpan.FromSeconds(60));
        Assert.True(StartPathRig.WaitUntil(() => rig.Attempt.Requests.Length == 1));
        // Then
        Assert.Equal(101, Assert.Single(rig.Attempt.Requests).ProcessId);
        Assert.Equal(1, rig.Get<InjectionProbeCache>().Latest!.Result.CountOf(ProcessClass.Missing));
    }
}
