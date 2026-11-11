using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Files;

/// <summary>rpc-rules.json의 저장과 감시. LDAP 규칙 파일과 같은 코드에 경로만 넘긴다(RPC-001 BR-42).</summary>
public sealed class RpcRuleFileTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    // Scenario: RPC-001/S-36 받은 RPC 규칙 파일을 그대로 저장하고 이전 파일을 .bak으로 남긴다
    [Fact]
    [Trait("Scenario", "RPC-001/S-36")]
    public void Save_NewRpcBytes_StoresThemUnchangedKeepsBackupAndLeavesLdapFileAlone()
    {
        var ldapPath = _folder.Write("ldap-rules.json", "ldap-original");
        var rpcPath = _folder.Write("rpc-rules.json", System.Text.Encoding.UTF8.GetString(RpcRig.Bytes("appendix-b/b2-1.json")));
        var store = new RuleFileStore(rpcPath, new PhysicalRuleFileSystem());
        var received = RpcRig.Bytes("appendix-b/b2-2.json");

        var result = store.Save(received);

        Assert.True(result.Succeeded);
        Assert.Equal(received, File.ReadAllBytes(rpcPath));
        Assert.Equal(RpcRig.Bytes("appendix-b/b2-1.json"), File.ReadAllBytes(rpcPath + ".bak"));
        Assert.Equal("ldap-original", File.ReadAllText(ldapPath));
    }

    // Scenario: RPC-001/S-41 RPC 규칙 파일 감시는 바뀐 내용만 다시 적용한다
    [Theory]
    [Trait("Scenario", "RPC-001/S-41")]
    [InlineData("appendix-b/b2-2.json", 2UL, false)]
    [InlineData("appendix-b/b2-1.json", 1UL, false)]
    [InlineData("broken", 1UL, true)]
    [InlineData(null, 1UL, true)]
    public void Poll_AfterChange_ReappliesOnlyChangedContent(string? change, ulong sequence, bool keepWarning)
    {
        var watch = StartWatching();

        Change(watch.Path, change);
        watch.Processor.NotifyChanged();
        watch.Rig.Clock.Advance(RuleChangeProcessor.QuietPeriod);
        watch.Processor.Poll();

        Assert.Equal(sequence, watch.Rig.Window.ReadSequence());
        Assert.Equal(keepWarning, watch.Rig.Log.Warnings.Any(line => line.Contains("이전 규칙을 유지합니다", StringComparison.Ordinal)));
        if (!keepWarning)
        {
            Assert.Empty(watch.Rig.Log.Warnings);
        }
    }

    // Scenario: RPC-001/S-42 깨진 파일이 고쳐지면 file invalid 사유가 사라진다
    [Fact]
    [Trait("Scenario", "RPC-001/S-42")]
    public void Poll_BrokenFileFixed_AppliesDocumentAndClearsFileInvalidReason()
    {
        var path = _folder.Write("rpc-rules.json", "{broken");
        _folder.Write("rpc-rules.json.bak", System.Text.Encoding.UTF8.GetString(RpcRig.Bytes("appendix-b/b2-2.json")));
        var rig = RpcRig.WithNativeRules();
        var store = new RuleFileStore(path, new FixedTimeFileSystem(RpcRig.FixtureUpdatedAt));
        var applier = rig.Applier();
        applier.ApplyStartup(new RpcStartupSelector(store, rig.Factory, rig.Reasons).Select());
        Assert.Equal("RPC rules file invalid: .bak 규칙으로 시작했습니다", rig.FileInvalidReason);
        var processor = ProcessorFor(store, applier, rig);

        File.WriteAllBytes(path, RpcRig.Bytes("appendix-b/b2-1.json"));
        processor.NotifyChanged();
        rig.Clock.Advance(RuleChangeProcessor.QuietPeriod);
        processor.Poll();

        var expected = RpcRig.Bytes("appendix-b/b2-1.canonical.json");
        Assert.Equal(expected, rig.Window.Document(0, expected.Length));
        Assert.DoesNotContain(rig.Reasons.Current, reason => reason.StartsWith("RPC rules file invalid:", StringComparison.Ordinal));
        rig.Dispose();
    }

    private static void Change(string path, string? change)
    {
        if (change is null)
        {
            File.Delete(path);
        }
        else
        {
            File.WriteAllBytes(path, change == "broken" ? "{broken"u8.ToArray() : RpcRig.Bytes(change));
        }
    }

    private static RuleChangeProcessor ProcessorFor(RuleFileStore store, RpcRuleApplier applier, RpcRig rig) =>
        new(store, applier, new RuleChangeOptions
        {
            Clock = rig.Clock,
            Reasons = rig.Reasons,
            Log = rig.Log,
            InvalidSlot = StatusReasonSlot.RpcRulesFileInvalid,
        });

    private Watching StartWatching()
    {
        var path = _folder.Write("rpc-rules.json", System.Text.Encoding.UTF8.GetString(RpcRig.Bytes("appendix-b/b2-1.json")));
        var rig = RpcRig.WithNativeRules();
        var store = new RuleFileStore(path, new FixedTimeFileSystem(RpcRig.FixtureUpdatedAt));
        var applier = rig.Applier();
        applier.Apply(store.Read(), ApplyOrigin.Startup);
        var baseline = new RuleFileBaseline();
        baseline.Update(store.Read().Bytes);
        var processor = new RuleChangeProcessor(store, applier, new RuleChangeOptions
        {
            Clock = rig.Clock,
            Reasons = rig.Reasons,
            Log = rig.Log,
            Baseline = baseline,
            InvalidSlot = StatusReasonSlot.RpcRulesFileInvalid,
        });
        return new Watching(rig, processor, path);
    }

    private sealed record Watching(RpcRig Rig, RuleChangeProcessor Processor, string Path);
}
