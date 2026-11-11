using System.Globalization;
using System.Text;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Files;

/// <summary>시작 때 RPC 규칙을 고르는 표(RPC-001 BR-43~46).</summary>
public sealed class RpcStartupSelectionTests : IDisposable
{
    private const string BackupReason = "RPC rules file invalid: .bak 규칙으로 시작했습니다";
    private const string EmptyReason = "RPC rules file invalid: 빈 규칙으로 시작했습니다";

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    // Scenario: RPC-001/S-37 시작 때 RPC 규칙을 표대로 고른다
    [Theory]
    [Trait("Scenario", "RPC-001/S-37")]
    [InlineData("appendix-b/b2-1.json", "appendix-b/b2-2.json", "appendix-b/b2-1.canonical.json", null)]
    [InlineData(null, "appendix-b/b2-2.json", "EMPTY", null)]
    [InlineData("broken", "appendix-b/b2-2.json", "appendix-b/b2-2.canonical.json", BackupReason)]
    [InlineData("broken", null, "EMPTY", EmptyReason)]
    [InlineData("extra/rpc-alias-unresolved.json", "broken", "EMPTY", EmptyReason)]
    public void Select_FileAndBackupStates_ChoosesDocumentAndReason(string? file, string? backup, string expectedDocument, string? reason)
    {
        using var rig = RpcRig.WithNativeRules();
        var files = new FixedStartupFiles(Load(file), Load(backup), RpcRig.FixtureUpdatedAt);

        var selection = new RpcStartupSelector(files, rig.Factory, rig.Reasons).Select();

        var expected = expectedDocument == "EMPTY" ? EmptyAtUnixZero() : RpcRig.Bytes(expectedDocument);
        Assert.Equal(expected, selection.Document!.Bytes.ToArray());
        Assert.Equal(reason, rig.FileInvalidReason);
    }

    // Scenario: RPC-001/S-37 시작 때 RPC 규칙을 표대로 고른다
    [Fact]
    [Trait("Scenario", "RPC-001/S-37")]
    public void Select_FileOverSizeLimitAfterNormalization_UsesBackup()
    {
        var modified = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var overhead = "CANON[]@".Length + modified.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture).Length;
        using var rig = RpcRig.WithScriptedRules(new ScriptedRules());
        var files = new ScriptedStartupFiles(new string('a', 1048577 - overhead), "GOOD-bak");

        var selection = new RpcStartupSelector(files, rig.Factory, rig.Reasons).Select();

        Assert.Equal(Encoding.UTF8.GetBytes($"CANON[GOOD-bak]@{modified.ToUnixTimeSeconds()}"), selection.Document!.Bytes.ToArray());
        Assert.Equal(BackupReason, rig.FileInvalidReason);
    }

    // Scenario: RPC-001/S-38 빈 RPC 규칙은 재시작해도 해시가 같고 파일로 만들지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-38")]
    public void Select_NoFilesTwice_WritesSameEmptyHashAndCreatesNoFile()
    {
        var path = _folder.PathOf("rpc-rules.json");
        var hashes = new List<ulong>();
        for (var start = 0; start < 2; start++)
        {
            using var rig = RpcRig.WithNativeRules();
            var store = new RuleFileStore(path, new PhysicalRuleFileSystem());
            var selection = new RpcStartupSelector(store, rig.Factory, rig.Reasons).Select();
            rig.Applier().ApplyStartup(selection);
            hashes.Add(rig.SlotDocumentHash(1));
        }

        Assert.Single(hashes.Distinct());
        Assert.Equal(ScriptedRules.Fnv(EmptyAtUnixZero()), hashes[0]);
        Assert.Empty(Directory.GetFiles(_folder.Root));
    }

    // Scenario: RPC-001/S-39 빈 규칙 문서를 만들지 못하면 쓰지 않고 not applied 사유를 켠다
    [Fact]
    [Trait("Scenario", "RPC-001/S-39")]
    public void Select_EmptyDocumentCannotBeBuilt_WritesNothingAndTurnsNotAppliedReasonOn()
    {
        using var rig = RpcRig.WithScriptedRules(new ScriptedRules { EmptyDocumentFailure = "라이브러리 호출 실패" });
        var selection = new RpcStartupSelector(new ScriptedStartupFiles("없음"), rig.Factory, rig.Reasons).Select();

        var outcome = rig.Applier().ApplyStartup(selection);

        Assert.False(outcome.Applied);
        Assert.Empty(rig.Window.Steps);
        Assert.Equal("RPC rules not applied by hook: 빈 규칙 문서를 만들지 못했습니다", rig.NotAppliedReason);
        Assert.Null(rig.FileInvalidReason);
    }

    // Scenario: RPC-001/S-40 시작 때의 적용은 RPC 규칙 파일과 .bak을 다시 쓰지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-40")]
    public void ApplyStartup_BrokenFileWithBackup_LeavesBothFilesByteAndTimeIdentical()
    {
        var path = _folder.Write("rpc-rules.json", "{broken");
        var backup = _folder.Write("rpc-rules.json.bak", Encoding.UTF8.GetString(RpcRig.Bytes("appendix-b/b2-2.json")));
        var past = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, past);
        File.SetLastWriteTimeUtc(backup, past);
        var before = (File.ReadAllBytes(path), File.ReadAllBytes(backup));
        using var rig = RpcRig.WithNativeRules();
        var store = new RuleFileStore(path, new PhysicalRuleFileSystem());

        var selection = new RpcStartupSelector(store, rig.Factory, rig.Reasons).Select();
        rig.Applier().ApplyStartup(selection);

        Assert.Equal(before.Item1, File.ReadAllBytes(path));
        Assert.Equal(before.Item2, File.ReadAllBytes(backup));
        Assert.Equal(past, File.GetLastWriteTimeUtc(path));
        Assert.Equal(past, File.GetLastWriteTimeUtc(backup));
    }

    /// <summary>BR-44의 빈 규칙: 계약 예시의 빈 문서에서 updatedAt만 Unix 0으로 바꾼 바이트.</summary>
    private static byte[] EmptyAtUnixZero() => Encoding.UTF8.GetBytes(
        Encoding.UTF8.GetString(RpcRig.Bytes("rpc-empty.canonical.json")).Replace("2026-11-04T00:00:00Z", "1970-01-01T00:00:00Z", StringComparison.Ordinal));

    private static byte[]? Load(string? name) => name switch
    {
        null => null,
        "broken" => "{broken"u8.ToArray(),
        _ => RpcRig.Bytes(name),
    };
}
