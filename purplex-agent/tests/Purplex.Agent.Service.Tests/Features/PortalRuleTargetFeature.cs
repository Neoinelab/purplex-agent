using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Support;
using static Purplex.Agent.Service.Tests.Support.PlatformFilterTexts;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 포털 RPC 배포와 조회는 target이 든 rpc-rules.json 하나를 다룬다(RPC-006 BR-21, BR-22).</summary>
public sealed class PortalRuleTargetFeature
{
    private const string Push = "rpc_config_push";
    private const string Pull = "rpc_config_pull";

    // Scenario: RPC-006/S-19 Windows 대상 규칙이 없는 포털 배포는 우리 필터를 지우고 성공으로 답한다
    [Fact]
    [Trait("Scenario", "RPC-006/S-19")]
    public async Task Push_NoWindowsTargetRule_RemovesOurFiltersAndAnswersSuccess()
    {
        // Given
        using var rig = new PortalRulesRig(new PortalRulesOptions
        {
            RpcFile = ContractSamples.ReadText("rules/appendix-b/b3.json"),
            RealPlatformFilters = true,
            SidResolver = new DomainControllersResolver(),
        });
        var engine = rig.Portal.Host.PlatformFilters.Engine;
        engine.WithOwn(PlatformFilterPlanner.Create(PlatformFilterRig.B3CanonicalBytes(), windowsAcceptsOpnum: true));
        await rig.StartAsync();
        var service = rig.Get<PlatformFilterService>();
        Assert.True(StartPathRig.WaitUntil(() => service.StartupCompleted.IsCompleted));
        Assert.Equal(PlatformFilterRig.B3Lines, engine.OwnLines);
        // When
        rig.PushRpc(ContractSamples.ReadText("rules/appendix-b/b2-1.json"));
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.True(rig.SuccessOf(Push));
        Assert.Equal("RPC rules updated successfully", rig.MessageOf(Push));
        Assert.Empty(engine.OwnLines);
        Assert.Contains(Cleared("규칙 없음", 3, 3), rig.Portal.Host.Log.Infos);
    }

    // Scenario: RPC-006/S-20 포털 조회는 target이 든 파일 글자를 그대로 돌려준다
    [Fact]
    [Trait("Scenario", "RPC-006/S-20")]
    public async Task Pull_AfterDeployingTargetedRules_ReturnsTheDeployedText()
    {
        // Given
        using var rig = new PortalRulesRig();
        await rig.StartAsync();
        var document = ContractSamples.ReadText("rules/extra/rpc-target-mixed.json");
        rig.PushRpc(document);
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.True(rig.SuccessOf(Push), rig.MessageOf(Push));
        // When
        rig.Send(PortalRuleSamples.Pull("rpc"));
        // Then
        Assert.True(rig.WaitForResponses(Pull, 1));
        var returned = PortalProbe.Payload(rig.Sent(Pull)[0]).GetProperty("document").GetString();
        Assert.Equal(document, returned);
        Assert.Contains("\"target\": \"both\"", returned, StringComparison.Ordinal);
    }

    /// <summary>b2-1.json의 별칭 DD만 SID로 푼다.</summary>
    private sealed class DomainControllersResolver : ISidResolver
    {
        public SidLookupResult Resolve(RuleLookup lookup) => lookup.Value == "DD"
            ? new SidLookupResult(SidLookupStatus.Resolved, "S-1-5-21-1111111111-2222222222-3333333333-516")
            : new SidLookupResult(SidLookupStatus.NameNotFound, null);
    }
}
