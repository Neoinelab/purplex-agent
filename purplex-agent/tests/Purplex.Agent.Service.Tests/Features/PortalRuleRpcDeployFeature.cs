using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 RPC 배포 뒤 내장 필터를 다시 처리하고 결과를 답한다(PORTAL-002 BR-10, BR-16~BR-19).</summary>
public sealed class PortalRuleRpcDeployFeature
{
    private const string Push = "rpc_config_push";

    private static async Task<PortalRulesRig> StartedAsync(string? rpcFile = null)
    {
        var rig = new PortalRulesRig(new PortalRulesOptions { RpcFile = rpcFile });
        await rig.StartAsync();
        return rig;
    }

    private static string FixturePush() => PortalSamples.Fixture("rpc-config-push.portal.json");

    // Scenario: PORTAL-002/S-20 정상 RPC 배포는 저장, 공유 메모리, 내장 필터 처리 뒤 바로 성공으로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-20")]
    public async Task Push_ValidDocument_SavesWritesFiltersThenAnswersM2WithoutDllReport()
    {
        // Given
        using var rig = await StartedAsync();
        var writesBefore = rig.RpcMemory.Documents.Count;
        // When
        rig.Send(FixturePush());
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.R1), rig.RpcBytes());
        Assert.Equal(writesBefore + 1, rig.RpcMemory.Documents.Count);
        Assert.Equal(1, rig.Filters.Calls);
        var calls = rig.Portal.Order.Calls.ToList();
        Assert.True(calls.LastIndexOf("RPC 문서 쓰기") < calls.IndexOf("내장 필터 처리"));
        Assert.Equal(
            """{"header":{"success":true,"message":"RPC rules updated successfully"}}""",
            PortalProbe.Payload(rig.Sent(Push)[0]).GetRawText());
    }

    // Scenario: PORTAL-002/S-21 내장 필터가 적용되지 않아도 파일을 저장했으면 성공으로 답한다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-21")]
    [InlineData(PlatformFilterReprocessKind.FileUnreadable, "RPC platform filters not applied: 파일을 읽지 못했습니다 (IOException)")]
    [InlineData(PlatformFilterReprocessKind.ValidationFailed, "RPC platform filters not applied: 파일 검증 실패 (오류 1개)")]
    [InlineData(PlatformFilterReprocessKind.ApplyFailed, "RPC platform filters not applied: 필터 추가 실패 (0x80320009)")]
    [InlineData(PlatformFilterReprocessKind.ClearFailed, "RPC platform filters not applied: 이전 필터 지우기 실패 (0x80070005)")]
    public async Task Push_FilterNotApplied_AnswersSuccessAndKeepsNewRpcRules(PlatformFilterReprocessKind kind, string reason)
    {
        // Given
        using var rig = await StartedAsync();
        rig.Filters.Result = new PlatformFilterReprocessResult(kind, reason);
        var writesBefore = rig.RpcMemory.Documents.Count;
        // When
        rig.Send(FixturePush());
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.R1), rig.RpcBytes());
        Assert.Equal(writesBefore + 1, rig.RpcMemory.Documents.Count);
        Assert.True(rig.SuccessOf(Push));
        Assert.Equal("RPC rules updated successfully", rig.MessageOf(Push));
    }

    // Scenario: PORTAL-002/S-22 내장 필터가 일부만 적용되거나 지워져도 배포는 성공이다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-22")]
    [InlineData(PlatformFilterReprocessKind.PartiallyCreated)]
    [InlineData(PlatformFilterReprocessKind.ClearedFileMissing)]
    [InlineData(PlatformFilterReprocessKind.ClearedNoRules)]
    public async Task Push_FilterPartialOrCleared_StillAnswersM2(PlatformFilterReprocessKind kind)
    {
        // Given
        using var rig = await StartedAsync();
        rig.Filters.Result = new PlatformFilterReprocessResult(kind, null);
        // When
        rig.Send(FixturePush());
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.True(rig.SuccessOf(Push));
        Assert.Equal("RPC rules updated successfully", rig.MessageOf(Push));
    }

    // Scenario: PORTAL-002/S-23 응답 뒤에 온 RPC 거부 보고로 되돌리지 않고 다시 답하지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-23")]
    public async Task Report_RejectionAfterAnswer_OnlyChangesStatusReason()
    {
        // Given
        using var rig = await StartedAsync();
        rig.Send(FixturePush());
        Assert.True(rig.WaitForResponses(Push, 1));
        var writes = rig.RpcMemory.Documents.Count;
        // When
        rig.Dll.RpcRejected(new RpcProcess("spoolsv.exe", 2048), "rule parse failed");
        // Then
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.R1), rig.RpcBytes());
        Assert.Equal(writes, rig.RpcMemory.Documents.Count);
        Assert.Contains(rig.Portal.Reasons, reason => reason.StartsWith("RPC rules not applied by hook: DLL이 거부함", StringComparison.Ordinal));
        Assert.Equal(1, rig.SettledCount(Push));
    }

    // Scenario: PORTAL-002/S-24 RPC 공유 메모리 쓰기가 실패해도 파일은 새 문서로 두고 성공으로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-24")]
    public async Task Push_MemoryWriteFails_AnswersSuccessKeepsFileAndSkipsFilters()
    {
        // Given
        using var rig = await StartedAsync(PortalRuleSamples.R0);
        rig.RpcMemory.FailNext("""객체 권한이 기대와 다릅니다 (Global\PurplexRpcRules)""");
        // When
        rig.Send(FixturePush());
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.R1), rig.RpcBytes());
        Assert.Equal(0, rig.Filters.Calls);
        Assert.Equal("RPC rules updated successfully", rig.MessageOf(Push));
    }

    // Scenario: PORTAL-002/S-25 검증에 실패한 RPC 배포는 내장 필터를 처리하지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-25")]
    public async Task Push_InvalidOpnum_AnswersM10AndSkipsFilters()
    {
        // Given
        using var rig = await StartedAsync(PortalRuleSamples.R0);
        // When
        rig.PushRpc(PortalRuleSamples.RpcBadOpnum);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal("Validation failed: 1 error", rig.MessageOf(Push));
        Assert.StartsWith("rules[0].match.opnum", rig.ValidationErrorsOf(Push)[0], StringComparison.Ordinal);
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.R0), rig.RpcBytes());
        Assert.Equal(0, rig.Filters.Calls);
    }

    // Scenario: PORTAL-002/S-66 Windows 내장 필터 적용에 실패하면 RPC 조회의 ruleUpdated는 거짓이다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-66")]
    [InlineData(null, true)]
    [InlineData("RPC platform filters partially applied: 규칙 1개를 만들지 않았습니다 (a)", true)]
    [InlineData("RPC platform filters not applied: Windows 필터 등록에 실패해 이전 필터를 유지합니다 (오류 0x80320009)", false)]
    public async Task Pull_FilterState_DecidesRuleUpdated(string? filterReason, bool expected)
    {
        // Given
        using var rig = await StartedAsync();
        rig.Send(FixturePush());
        Assert.True(rig.WaitForResponses(Push, 1));
        rig.Dll.RpcUpdated(new RpcProcess("spoolsv.exe", 2048));
        if (filterReason is not null)
        {
            rig.Get<StatusReasons>().Set(StatusReasonSlot.PlatformFilters, filterReason);
        }

        // When
        rig.Send(PortalRuleSamples.Pull("rpc"));
        // Then
        Assert.True(rig.WaitForResponses("rpc_config_pull", 1));
        Assert.Equal(expected, PortalProbe.Payload(rig.Sent("rpc_config_pull")[0]).GetProperty("ruleUpdated").GetBoolean());
    }
}
