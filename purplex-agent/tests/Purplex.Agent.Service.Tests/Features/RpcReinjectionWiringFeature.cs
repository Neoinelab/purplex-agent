using System.Collections.Concurrent;
using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 서비스 조립이 정기 조사, 시도 기록, 해제 보고, 조회 응답을 하나로 잇는다(PORTAL-004 BR-36~BR-52).
/// 주입 작업과 조사는 실제 조립이고 프로세스 정보와 주입 시도만 가짜다.
/// </summary>
public sealed class RpcReinjectionWiringFeature
{
    private const string Pull = "rpc_config_pull";

    private static async Task<PortalRulesRig> StartedAsync(
        CountingAttempt attempt, (int Pid, string Name, string Path) target, IReadOnlyDictionary<string, string>? settings = null)
    {
        var options = new PortalRulesOptions { RpcFile = PortalRuleSamples.R0, InjectionAttempt = attempt };
        var rig = new PortalRulesRig(settings is null ? options : options with { Settings = settings });
        rig.Portal.Host.Processes.Add(target.Pid, target.Name, ProbeSamples.Missing() with { ImagePath = target.Path });
        await rig.StartAsync();
        Assert.True(PortalRig.WaitUntil(() => RecordedAttempts(rig, target.Pid) == 1), "첫 주입 시도가 없습니다");
        rig.Portal.Settle();
        return rig;
    }

    // 대역의 호출 수는 결과가 시도 기록에 남기 전에 오른다. 조회가 읽는 기록을 기다린다(가짜 프로세스의 생성 시각은 1).
    private static int RecordedAttempts(PortalRulesRig rig, int processId) =>
        rig.Get<RpcAttemptLedger>().Find(processId, 1)?.Attempts ?? 0;

    private static void NextScan(PortalRulesRig rig)
    {
        rig.Advance(60);
        rig.Portal.Settle();
    }

    private static JsonElement ItemOf(PortalRulesRig rig, int processId)
    {
        rig.Send(PortalRuleSamples.Pull("rpc"));
        Assert.True(rig.WaitForResponses(Pull, 1));
        var payload = PortalProbe.Payload(rig.Sent(Pull)[0]);
        Assert.False(payload.GetProperty("ruleUpdated").GetBoolean());
        return Assert.Single(
            payload.GetProperty("notInjectedReason").EnumerateArray().ToList(),
            item => item.GetProperty("processId").ValueKind == JsonValueKind.Number && item.GetProperty("processId").GetInt32() == processId);
    }

    // Scenario: PORTAL-004/S-33 확실한 실패는 정기 조사마다 한 번씩 모두 3번까지 시도한다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-33")]
    public async Task Host_CertainFailureAcrossScans_AttemptsThreeTimesAndReportsFail()
    {
        // Given
        var attempt = new CountingAttempt(101, AttemptResult.Failure(AttemptSteps.CreateThread, 5));
        using var rig = await StartedAsync(attempt, (101, "svc101.exe", @"C:\Windows\System32\svc.exe"));
        // When
        NextScan(rig);
        Assert.True(PortalRig.WaitUntil(() => RecordedAttempts(rig, 101) == 2));
        NextScan(rig);
        Assert.True(PortalRig.WaitUntil(() => RecordedAttempts(rig, 101) == 3));
        NextScan(rig);
        // Then
        Assert.Equal(3, attempt.CountOf(101));
        var item = ItemOf(rig, 101);
        Assert.Equal(
            ("fail", 3, "주입 실패 (단계 스레드 만들기, 오류 5)"),
            (item.GetProperty("reason").GetString()!, item.GetProperty("attempts").GetInt32(), item.GetProperty("detail").GetString()!));
        Assert.Equal(
            "RPC protection not injected: svc101.exe(101, 시도 3번, 이유: 주입 실패 (단계 스레드 만들기, 오류 5))",
            rig.Get<StatusReasons>().Get(StatusReasonSlot.RpcNotInjected));
    }

    // Scenario: PORTAL-004/S-39 정확히 두 글자만 time_over이다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-39")]
    public async Task Host_LsassDllReleasedByTimeout_ReportsTimeOverFromTheRemovalReport()
    {
        // Given: LSASS는 다시 시도하지 않으므로 해제 사유가 그대로 항목이 된다.
        const string Reason = "첫 RPC 규칙 문서 대기 시간 초과 (25초)";
        var attempt = new CountingAttempt(712, AttemptResult.Success);
        var lsass = Path.Combine(Environment.SystemDirectory, "lsass.exe");
        using var rig = await StartedAsync(attempt, (712, "lsass.exe", lsass));
        // When
        rig.Portal.Host.SendRpcLine(
            RpcEvents.Serialize(new Dictionary<string, object>
            {
                ["Operation"] = "protection_removed",
                ["User"] = "SYSTEM",
                ["Action"] = "Allowed",
                ["ProcessID"] = 712,
                ["ProcessName"] = "lsass.exe",
                ["Reason"] = Reason,
                ["NativeEventId"] = 1L,
                ["Timestamp"] = 1700000000000L,
            }),
            712);
        NextScan(rig);
        // Then
        Assert.Equal(1, attempt.CountOf(712));
        var item = ItemOf(rig, 712);
        Assert.Equal(
            ("time_over", 1, $"DLL이 보호를 해제했습니다 ({Reason})"),
            (item.GetProperty("reason").GetString()!, item.GetProperty("attempts").GetInt32(), item.GetProperty("detail").GetString()!));
    }

    // Scenario: PORTAL-004/S-56 조사를 끈 서비스 호스트의 RPC 조회는 실패한 프로세스를 fail 항목으로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-56")]
    public async Task Host_ProbeOffAndOneFailedAttempt_IsNotUpdatedWithFailItem()
    {
        // Given: 다른 프로세스는 현재 문서를 적용했으므로 거짓의 까닭은 실패 항목뿐이다.
        var attempt = new CountingAttempt(101, AttemptResult.Failure(AttemptSteps.CreateThread, 5));
        var probeOff = new Dictionary<string, string> { ["RpcInjectionProbeIntervalSec"] = "0" };
        using var rig = await StartedAsync(attempt, (101, "svc101.exe", @"C:\Windows\System32\svc.exe"), probeOff);
        rig.Dll.RpcUpdated(new RpcProcess("svc900.exe", 900));
        // When
        var item = ItemOf(rig, 101);
        // Then
        Assert.Equal(
            ("fail", 1, "주입 실패 (단계 스레드 만들기, 오류 5)"),
            (item.GetProperty("reason").GetString()!, item.GetProperty("attempts").GetInt32(), item.GetProperty("detail").GetString()!));
    }

    /// <summary>대상 PID에만 정한 결과를 돌려주고 나머지는 성공하는 주입 시도 대역.</summary>
    private sealed class CountingAttempt(int target, AttemptResult result) : IInjectionAttempt
    {
        private readonly ConcurrentQueue<int> _calls = new();

        public int CountOf(int processId) => _calls.Count(call => call == processId);

        public ProtectionRead ReadProtection(InjectionRequest request) => ProtectionRead.No;

        public AttemptResult Run(InjectionRequest request)
        {
            _calls.Enqueue(request.ProcessId);
            return request.ProcessId == target ? result : AttemptResult.Success;
        }
    }
}
