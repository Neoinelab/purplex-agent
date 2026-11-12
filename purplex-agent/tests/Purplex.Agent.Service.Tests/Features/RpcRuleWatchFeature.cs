using Purplex.Agent.Core.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 에이전트는 켠 보호의 규칙 파일만 감시한다(RPC-004 BR-14, BR-17).
/// 규칙 문서는 규칙 처리 Fake의 글자로 정한다: "SYNTAX"로 시작하면 문법 오류, 그 밖은 정상.
/// </summary>
public sealed class RpcRuleWatchFeature
{
    // Scenario: RPC-004/S-17 rpc-rules.json을 바꾸면 RPC 공유 메모리에 새 일련번호로 쓴다
    [Fact]
    [Trait("Scenario", "RPC-004/S-17")]
    public async Task Change_RpcRulesFileEdited_WritesNewDocumentWithNextSequence()
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = "Rpc", RealLoops = true });
        StartPathRig.WriteFile(rig.RpcRulesPath, "GOOD-A");
        await rig.StartAsync();
        rig.WaitForRpcPath(timers: 1);
        StartPathRig.WriteFile(rig.RpcRulesPath, "GOOD-B with one more rule");
        var expected = rig.Get<RpcDocumentFactory>()
            .Create(new RuleFileContent(File.ReadAllBytes(rig.RpcRulesPath), new DateTimeOffset(File.GetLastWriteTimeUtc(rig.RpcRulesPath), TimeSpan.Zero)))
            .Document!;
        // When
        rig.RpcWatch.Notify();
        rig.Tick(600);
        // Then
        Assert.True(StartPathRig.WaitUntil(() => rig.RpcWriter.Calls == 2));
        var second = rig.RpcWriter.Documents[1];
        Assert.Equal(expected.Bytes.ToArray(), second.Bytes);
        Assert.Equal(rig.RpcWriter.Documents[0].Sequence + 1, second.Sequence);
    }

    // Scenario: RPC-004/S-18 LDAP 규칙 파일과 RPC 규칙 파일은 서로의 쓰기를 부르지 않는다
    [Theory]
    [Trait("Scenario", "RPC-004/S-18")]
    [InlineData("Both", "L", 1, 0)]
    [InlineData("Both", "R", 0, 1)]
    [InlineData("Rpc", "L", 0, 0)]
    [InlineData("Ldap", "R", 0, 0)]
    public async Task Change_OneRulesFile_CausesOnlyItsOwnWrite(string mode, string changed, int ldapDelta, int rpcDelta)
    {
        // Given
        using var rig = new StartPathRig(new RigOptions { Mode = mode, RealLoops = true });
        StartPathRig.WriteFile(rig.LdapRulesPath, "GOOD-L1");
        StartPathRig.WriteFile(rig.RpcRulesPath, "GOOD-R1");
        await rig.StartAsync();
        var timers = mode == "Both" ? 2 : 1;
        if (rig.RpcAllowed)
        {
            rig.WaitForRpcPath(timers);
        }

        if (rig.LdapAllowed)
        {
            rig.WaitForLdapPath(timers);
        }

        var ldapBefore = rig.LdapEffects.Writes;
        var rpcBefore = rig.RpcWriter.Calls;
        var watch = changed == "L" ? rig.LdapWatch : rig.RpcWatch;
        StartPathRig.WriteFile(changed == "L" ? rig.LdapRulesPath : rig.RpcRulesPath, "GOOD-changed");
        // When
        watch.Notify();
        rig.Tick(600);
        // Then
        Assert.True(StartPathRig.WaitUntil(() => rig.LdapEffects.Writes - ldapBefore >= ldapDelta && rig.RpcWriter.Calls - rpcBefore >= rpcDelta));
        Thread.Sleep(300);
        Assert.Equal(ldapDelta, rig.LdapEffects.Writes - ldapBefore);
        Assert.Equal(rpcDelta, rig.RpcWriter.Calls - rpcBefore);
    }
}
