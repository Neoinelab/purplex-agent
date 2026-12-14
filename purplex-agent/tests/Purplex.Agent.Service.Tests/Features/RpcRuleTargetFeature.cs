using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Tests.Support;
using static Purplex.Agent.Service.Tests.Support.PlatformFilterTexts;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 두 처리는 rpc-rules.json 하나를 따로 감시한다(RPC-006 BR-13, BR-18, BR-20).
/// 호스트 조립과 실제 purplex-rules.dll을 쓰고 Windows 필터 엔진·공유 메모리·파일 감시만 Fake로 바꾼다.
/// </summary>
public sealed class RpcRuleTargetFeature
{
    private const string LegacyDocument =
        "{\"apiVersion\":\"purplex/v1\",\"kind\":\"RpcPlatformFilterSet\",\"rules\":[{\"name\":\"옛 규칙\",\"action\":\"block\",\"match\":{\"uuid\":\"367abb81-9844-35f1-ad32-98f038001003\"}}]}";

    private const string BothRemote =
        "{\"apiVersion\":\"purplex/v1\",\"kind\":\"RpcRuleSet\",\"rules\":[{\"action\":\"block\",\"target\":\"both\",\"match\":{\"uuid\":\"df1941c5-fe89-4e79-bf10-463657acf44d\",\"protocol\":\"remote\"}}]}";

    private const string BothRemoteError =
        "rules[0].match.protocol: target이 both인 규칙에는 remote를 쓸 수 없습니다 (platform으로 쓰세요)";

    private static readonly string[] MixedDecisions =
    [
        "allow 3 uuid=338cd001-2244-31f1-aaaa-900038001003 ip=10.0.70.5 | 원격 레지스트리 허용 - 관리 서버",
        "block 2 uuid=df1941c5-fe89-4e79-bf10-463657acf44d protocol=remote | EFSRPC 원격 호출 차단",
        "block 1 uuid=338cd001-2244-31f1-aaaa-900038001003 protocol=ncacn_ip_tcp | 원격 레지스트리 차단 - TCP",
    ];

    private static string Mixed => ContractSamples.ReadText("rules/extra/rpc-target-mixed.json");

    // Scenario: RPC-006/S-16 서비스 시작 때 Windows 필터는 rpc-rules.json에서 오고 옛 파일은 쓰이지 않는다
    [Fact]
    [Trait("Scenario", "RPC-006/S-16")]
    public async Task Start_MixedFileAndLegacyFile_AppliesFromRpcRulesAndLeavesLegacyFile()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Both", RealRules = true });
        Save(rig.RpcRulesPath, Mixed);
        Save(rig.LegacyPlatformFiltersPath, LegacyDocument);
        var legacyBefore = File.ReadAllBytes(rig.LegacyPlatformFiltersPath);
        // When
        await rig.StartAsync();
        WaitForPlatformStartup(rig);
        // Then
        Assert.Equal(MixedDecisions, Decisions(rig));
        Assert.Equal(legacyBefore, File.ReadAllBytes(rig.LegacyPlatformFiltersPath));
    }

    // Scenario: RPC-006/S-17 dll 규칙만 바뀌어도 두 처리가 각자 다시 처리한다
    [Fact]
    [Trait("Scenario", "RPC-006/S-17")]
    public async Task Change_DllRuleOnly_BothProcessorsHandleTheFileAgain()
    {
        // Given
        using var rig = await StartedWithMixedAsync();
        var engine = rig.PlatformFilters.Engine;
        var commits = engine.CommittedTransactions.Count;
        var sequence = rig.RpcWriter.Documents[0].Sequence;
        var changed = Mixed.Replace("\"opnum\": 3", "\"opnum\": 4", StringComparison.Ordinal);
        Assert.NotEqual(Mixed, changed);
        // When
        SaveAndNotify(rig, changed);
        // Then
        Assert.True(PollUntil(rig, () => rig.RpcWriter.Documents.Count == 2 && engine.CommittedTransactions.Count == commits + 1));
        var second = rig.RpcWriter.Documents[1];
        Assert.Equal(sequence + 1, second.Sequence);
        Assert.Contains("\"opnum\":4", System.Text.Encoding.UTF8.GetString(second.Bytes), StringComparison.Ordinal);
        Assert.Equal(MixedDecisions, Decisions(rig));
        Assert.Null(rig.Reason(StatusReasonSlot.PlatformFilters));
    }

    // Scenario: RPC-006/S-18 검증에 실패한 파일은 두 층 모두 이전 상태를 둔다
    [Fact]
    [Trait("Scenario", "RPC-006/S-18")]
    public async Task Change_InvalidFile_KeepsBothLayersAndReportsThePlatformReason()
    {
        // Given
        using var rig = await StartedWithMixedAsync();
        var sequence = rig.RpcWriter.Documents[0].Sequence;
        // When
        SaveAndNotify(rig, BothRemote);
        // Then
        Assert.True(PollUntil(rig, () => rig.Reason(StatusReasonSlot.PlatformFilters) is not null));
        PollUntil(rig, () => rig.RpcWriter.Documents.Count > 1, TimeSpan.FromSeconds(1));
        Assert.Equal(sequence, Assert.Single(rig.RpcWriter.Documents).Sequence);
        Assert.Equal(MixedDecisions, Decisions(rig));
        Assert.Equal(ReasonInvalid(BothRemoteError), rig.Reason(StatusReasonSlot.PlatformFilters));
    }

    private static async Task<StartPathRig> StartedWithMixedAsync()
    {
        var rig = new StartPathRig(new RigOptions { Mode = "Both", RealRules = true, RealLoops = true });
        Save(rig.RpcRulesPath, Mixed);
        await rig.StartAsync();
        WaitForPlatformStartup(rig);
        rig.WaitForRpcPath(timers: 1);
        Assert.True(StartPathRig.WaitUntil(() => rig.RpcWriter.Documents.Count == 1));
        Assert.Equal(MixedDecisions, Decisions(rig));
        return rig;
    }

    private static void Save(string path, string text)
    {
        StartPathRig.WriteFile(path, text);
        File.SetLastWriteTimeUtc(path, PlatformFilterRig.FileTime.UtcDateTime);
    }

    private static void SaveAndNotify(StartPathRig rig, string text)
    {
        StartPathRig.WriteFile(rig.RpcRulesPath, text);
        rig.PlatformFilters.Watcher.Raise();
        rig.RpcWatch.Notify();
    }

    private static void WaitForPlatformStartup(StartPathRig rig)
    {
        var service = rig.Get<PlatformFilterService>();
        Assert.True(StartPathRig.WaitUntil(() => service.StartupCompleted.IsCompleted));
    }

    // 조용한 시간(500ms)이 지나야 처리하므로 가짜 시계를 조금씩 옮기며 조건을 기다린다.
    private static bool PollUntil(StartPathRig rig, Func<bool> condition, TimeSpan? limit = null)
    {
        var processor = rig.Host.Services.GetRequiredService<PlatformFilterChangeProcessor>();
        return SpinWait.SpinUntil(
            () =>
            {
                rig.Tick(200);
                processor.Poll();
                Thread.Sleep(20);
                return condition() && !processor.IsProcessing;
            },
            limit ?? TimeSpan.FromSeconds(10));
    }

    private static List<string> Decisions(StartPathRig rig) =>
        rig.PlatformFilters.Engine.OwnLines.Where(line => !line.StartsWith("audit ", StringComparison.Ordinal)).ToList();
}
