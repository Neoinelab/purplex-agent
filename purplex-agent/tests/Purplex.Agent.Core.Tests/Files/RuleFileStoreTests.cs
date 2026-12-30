using System.Text;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Files;

public sealed class RuleFileStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>실제 파일 시스템을 감싸되 이름 바꾸기(Replace)만 실패시키는 대역.</summary>
    private sealed class FailingReplaceFileSystem : IRuleFileSystem
    {
        private readonly PhysicalRuleFileSystem _inner = new();

        public bool Exists(string path) => _inner.Exists(path);

        public byte[] ReadAllBytes(string path) => _inner.ReadAllBytes(path);

        public void WriteAllBytes(string path, byte[] bytes) => _inner.WriteAllBytes(path, bytes);

        public void Copy(string source, string destination) => _inner.Copy(source, destination);

        public void Replace(string source, string destination) => throw new IOException("이름 바꾸기 실패 흉내");

        public void Delete(string path) => _inner.Delete(path);

        public DateTimeOffset GetLastWriteTime(string path) => _inner.GetLastWriteTime(path);
    }

    // Scenario: LDAP-001/S-36 받은 그대로 저장하고 이전 파일을 .bak으로 남긴다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-36")]
    public void Save_NewBytes_StoresThemUnchangedAndKeepsOldFileAsBackup()
    {
        var path = _folder.Write("ldap-rules.json", "old");
        var received = Encoding.UTF8.GetBytes("{\n    \"rules\": [ ],\n    \"x\": \"*\"\n}\n");
        var store = new RuleFileStore(path, new PhysicalRuleFileSystem());

        var result = store.Save(received);

        Assert.True(result.Succeeded);
        Assert.Equal(received, File.ReadAllBytes(path));
        Assert.Equal("old", File.ReadAllText(path + ".bak"));
        Assert.Equal(["ldap-rules.json", "ldap-rules.json.bak"], FileNames());
    }

    // Scenario: LDAP-001/S-37 저장이 실패하면 원래 파일이 남는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-37")]
    public void Save_RenameFails_ReturnsErrorAndKeepsOriginalFileWithoutTempFile()
    {
        var path = _folder.Write("ldap-rules.json", "old");
        var store = new RuleFileStore(path, new FailingReplaceFileSystem());

        var result = store.Save("new"u8.ToArray());

        Assert.False(result.Succeeded);
        Assert.Equal("old", File.ReadAllText(path));
        Assert.DoesNotContain(FileNames(), name => name != "ldap-rules.json" && name != "ldap-rules.json.bak");
    }

    // Scenario: PORTAL-002/S-65 되돌린 파일은 이전 파일의 수정 시각을 그대로 가진다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-65")]
    public void RestoreFromBackup_AfterSave_KeepsOriginalModifiedTime()
    {
        var path = _folder.Write("ldap-rules.json", "old");
        var original = new DateTime(2026, 11, 2, 9, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, original);
        var store = new RuleFileStore(path, new PhysicalRuleFileSystem());
        store.Save("new"u8.ToArray());

        store.RestoreFromBackup();

        Assert.Equal("old", File.ReadAllText(path));
        Assert.Equal(original, File.GetLastWriteTimeUtc(path));
    }

    [Fact]
    public void SaveLastApplied_ThenRead_ReturnsSameBytesAndLeavesRulesAndBackupAlone()
    {
        var path = _folder.Write("ldap-rules.json", "rules");
        _folder.Write("ldap-rules.json.bak", "backup");
        var store = new RuleFileStore(path, new PhysicalRuleFileSystem());
        Assert.Null(store.ReadLastApplied());

        var saved = store.SaveLastApplied("applied"u8.ToArray());

        Assert.True(saved.Succeeded);
        Assert.Equal("applied"u8.ToArray(), store.ReadLastApplied()!.Bytes.ToArray());
        Assert.Equal("rules", File.ReadAllText(path));
        Assert.Equal("backup", File.ReadAllText(path + ".bak"));
        Assert.Equal(["ldap-rules.json", "ldap-rules.json.applied", "ldap-rules.json.bak"], FileNames());
    }

    [Fact]
    public void SaveLastApplied_RenameFails_ReportsErrorTypeAndLeavesNoTempFile()
    {
        var path = _folder.Write("ldap-rules.json", "rules");
        var store = new RuleFileStore(path, new FailingReplaceFileSystem());

        var saved = store.SaveLastApplied("applied"u8.ToArray());

        Assert.False(saved.Succeeded);
        Assert.Equal(nameof(IOException), saved.ExceptionType);
        Assert.Equal(["ldap-rules.json"], FileNames());
    }

    private List<string> FileNames() => Directory.GetFiles(_folder.Root).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList()!;
}
