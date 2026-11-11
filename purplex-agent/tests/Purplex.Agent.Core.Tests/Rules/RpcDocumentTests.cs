using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Rules;

/// <summary>RPC 규칙 파일이 RPC 문서가 되어 공유 메모리 칸에 올라가는 과정(RPC-001 3.3절).</summary>
public sealed class RpcDocumentTests
{
    private const string SizeError = "RPC 규칙 문서: 크기가 상한 1048576바이트를 넘었습니다 ({0}바이트)";

    // Scenario: RPC-001/S-06 규칙 파일을 RPC 문서로 바꾸면 정규화 바이트와 같다
    [Theory]
    [Trait("Scenario", "RPC-001/S-06")]
    [InlineData("rpc-empty.canonical.json", "rpc-empty.canonical.json", "rpc-empty.hash")]
    [InlineData("appendix-b/b2-1.json", "appendix-b/b2-1.canonical.json", "appendix-b/b2-1.hash")]
    [InlineData("appendix-b/b2-2.json", "appendix-b/b2-2.canonical.json", "appendix-b/b2-2.hash")]
    public void Apply_RuleFile_WritesCanonicalBytesAndFixtureHash(string file, string canonical, string hash)
    {
        using var rig = RpcRig.WithNativeRules();

        var outcome = rig.Applier().Apply(RpcRig.File(file), ApplyOrigin.OperatorEdit);

        var expected = RpcRig.Bytes(canonical);
        Assert.True(outcome.Applied);
        Assert.Equal(expected, rig.Window.Document(1, expected.Length));
        Assert.Equal(Convert.ToUInt64(RuleFixtures_Text(hash), 16), rig.SlotDocumentHash(1));
        Assert.Equal(ScriptedRules.Fnv(expected), rig.SlotDocumentHash(1));
    }

    // Scenario: RPC-001/S-07 검증이나 정규화에 실패한 파일은 공유 메모리에 쓰지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-07")]
    public void Apply_LdapKindFile_FailsWithKindErrorAndKeepsSequence()
    {
        using var rig = RpcRig.WithNativeRules(windowSequence: 3);
        var file = RpcRig.File("ldap-empty.json");
        using var native = new Purplex.Agent.Infrastructure.Rules.NativeRuleDocumentValidator(AppContext.BaseDirectory);
        var kindErrors = native.Validate(file.Bytes.Span, RuleKind.RpcRuleSet).Errors;

        var outcome = rig.Applier().Apply(file, ApplyOrigin.OperatorEdit);

        Assert.False(outcome.Applied);
        Assert.NotEmpty(kindErrors);
        Assert.Equal(kindErrors, outcome.Errors);
        Assert.Equal(3UL, rig.Window.ReadSequence());
    }

    // Scenario: RPC-001/S-07 검증이나 정규화에 실패한 파일은 공유 메모리에 쓰지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-07")]
    public void Apply_UnresolvedAlias_FailsWithRecordedErrorAndKeepsSequence()
    {
        using var rig = RpcRig.WithNativeRules(windowSequence: 3);

        var outcome = rig.Applier().Apply(RpcRig.File("extra/rpc-alias-unresolved.json"), ApplyOrigin.OperatorEdit);

        Assert.False(outcome.Applied);
        Assert.Equal(RuleFixtures_Lines("extra/rpc-alias-unresolved.errors.txt"), outcome.Errors);
        Assert.Equal(3UL, rig.Window.ReadSequence());
    }

    // Scenario: RPC-001/S-08 정규화한 문서가 1048576바이트를 넘으면 쓰지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-08")]
    public void Apply_CanonicalExactlyAtLimit_SucceedsWithNextSequence()
    {
        using var rig = RpcRig.WithScriptedRules(new ScriptedRules(), windowSequence: 3);

        var outcome = rig.Applier().Apply(ScriptedFileWithCanonicalSize(1048576), ApplyOrigin.OperatorEdit);

        Assert.True(outcome.Applied);
        Assert.Equal(4UL, rig.Window.ReadSequence());
    }

    // Scenario: RPC-001/S-08 정규화한 문서가 1048576바이트를 넘으면 쓰지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-08")]
    public void Apply_CanonicalOneByteOverLimit_FailsWithRpcSizeMessageAndKeepsSequence()
    {
        using var rig = RpcRig.WithScriptedRules(new ScriptedRules(), windowSequence: 3);

        var outcome = rig.Applier().Apply(ScriptedFileWithCanonicalSize(1048577), ApplyOrigin.OperatorEdit);

        Assert.False(outcome.Applied);
        Assert.Equal([SizeError.Replace("{0}", "1048577", StringComparison.Ordinal)], outcome.Errors);
        Assert.Equal(3UL, rig.Window.ReadSequence());
    }

    // Scenario: RPC-001/S-09 RPC 칸 정보에 RPC 설정 값이 적힌다
    [Fact]
    [Trait("Scenario", "RPC-001/S-09")]
    public void Apply_WithRpcSettings_WritesRpcIntervalAndLineLimitToSlotInfo()
    {
        var context = new SettingsContext { ProgramDataDirectory = @"D:\pd", ProgramFilesDirectory = @"D:\pf", MachineName = "DC01" };
        var settings = AgentSettingsFactory.Create(
            new Dictionary<string, string?>
            {
                ["Agent:RuleCheckIntervalSec"] = "7",
                ["Agent:NativeEventQueueMaxLines"] = "65536",
                ["Agent:RpcNativeEventQueueMaxLines"] = "300",
            },
            context).Settings!;
        using var rig = RpcRig.WithNativeRules();

        rig.Applier(SharedRuleSlotSettings.ForRpc(settings)).Apply(RpcRig.File("appendix-b/b2-1.json"), ApplyOrigin.OperatorEdit);

        var info = rig.Window.Slice(SharedRuleLayout.SlotInfoOffset(1), SharedRuleLayout.SlotInfoSize);
        Assert.Equal(7, BinaryPrimitives.ReadInt32LittleEndian(info.AsSpan(24)));
        Assert.Equal(300, BinaryPrimitives.ReadInt32LittleEndian(info.AsSpan(28)));
    }

    // Scenario: RPC-001/S-10 RPC 공유 메모리에 쓰지 못하면 사유가 켜지고 다음 성공에서 꺼진다
    [Fact]
    [Trait("Scenario", "RPC-001/S-10")]
    public void Apply_AfterOwnerFailureThenSuccess_ReasonTurnsOnThenOffAndLdapMemoryUntouched()
    {
        const string failure = @"객체 소유자가 허용되지 않습니다 (Global\PurplexRpcRules)";
        using var rig = RpcRig.WithNativeRules();
        using var ldapWindow = FakeSharedRuleWindow.WithSequence(4);
        var inner = new SharedRuleDocumentWriter(rig.Window, rig.Window, new SharedRuleSlotSettings(1, 8192));
        var writer = new FlakyWriter(inner) { FailWith = failure };
        var applier = rig.ApplierOver(writer);
        applier.Apply(RpcRig.File("appendix-b/b2-1.json"), ApplyOrigin.OperatorEdit);
        Assert.Equal("RPC rules not applied by hook: " + failure, rig.NotAppliedReason);

        writer.FailWith = null;
        var outcome = applier.Apply(RpcRig.File("appendix-b/b2-1.json"), ApplyOrigin.OperatorEdit);

        Assert.True(outcome.Applied);
        Assert.DoesNotContain(rig.Reasons.Current, reason => reason.StartsWith("RPC rules not applied by hook:", StringComparison.Ordinal));
        Assert.Equal(4UL, ldapWindow.ReadSequence());
    }

    private static RuleFileContent ScriptedFileWithCanonicalSize(int size)
    {
        var modified = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var overhead = "CANON[]@".Length + modified.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture).Length;
        return new RuleFileContent(Encoding.UTF8.GetBytes(new string('a', size - overhead)), modified);
    }

    private static string RuleFixtures_Text(string path) => Purplex.Agent.Core.Tests.Contracts.RuleFixtures.Text(path);

    private static IReadOnlyList<string> RuleFixtures_Lines(string path) => Purplex.Agent.Core.Tests.Contracts.RuleFixtures.Lines(path);

    /// <summary>실패를 지시할 수 있는 쓰기 창구 대역. FailWith가 있으면 그 문구로 실패하고, 없으면 진짜 쓰기에 맡긴다.</summary>
    private sealed class FlakyWriter : ISharedRuleWriter
    {
        private readonly ISharedRuleWriter _inner;

        public FlakyWriter(ISharedRuleWriter inner)
        {
            _inner = inner;
        }

        public string? FailWith { get; set; }

        public SharedRuleWriteResult Write(ReadOnlySpan<byte> document) =>
            FailWith is null ? _inner.Write(document) : new SharedRuleWriteResult(false, 0, FailWith);
    }
}
