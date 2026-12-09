using Purplex.Agent.Core.Rules;
using Purplex.Agent.Infrastructure.Accounts;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.TestEnvironment;

namespace Purplex.Agent.Integration.Tests;

/// <summary>OS 계정 조회와 파일 시스템 감시를 실제로 확인한다. 계정 이름은 Windows 언어에 따라 달라 설정 파일에서 읽는다.</summary>
public sealed class WindowsAccountIntegrationTests : IDisposable
{
    private readonly string _folder = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), "purplex-it-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // 임시 폴더 정리 실패가 결과를 바꾸지 않게 한다.
        }
    }

    // Scenario: LDAP-001/S-87 OS로 이름을 SID로 바꾼다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-87")]
    [InlineData("accounts.adminsName", RuleLookupKind.AccountName, "S-1-5-32-544")]
    [InlineData("accounts.systemName", RuleLookupKind.AccountName, "S-1-5-18")]
    [InlineData("BA", RuleLookupKind.SddlAlias, "S-1-5-32-544")]
    [InlineData("SY", RuleLookupKind.SddlAlias, "S-1-5-18")]
    [InlineData("accounts.missingName", RuleLookupKind.AccountName, null)]
    public void Resolve_NameOrAlias_GivesOsSidOrLeavesNameOut(string nameOrValueKey, RuleLookupKind kind, string? sid)
    {
        var name = kind == RuleLookupKind.AccountName ? IntegrationValues.Require(nameOrValueKey) : nameOrValueKey;
        var resolver = new WindowsSidResolver();

        var result = resolver.Resolve(new RuleLookup(kind, name));

        Assert.Equal(sid, result.Sid);
        Assert.Equal(sid is not null, result.Status == SidLookupStatus.Resolved);
    }

    // Scenario: AGT-002/S-21 실제 Windows에서 없는 계정 이름은 이름 없음이다
    [Fact]
    [Trait("Scenario", "AGT-002/S-21")]
    public void Resolve_MissingAccountName_ReportsNameNotFound()
    {
        var name = IntegrationValues.Require("accounts.missingName");
        var resolver = new WindowsSidResolver();

        var result = resolver.Resolve(new RuleLookup(RuleLookupKind.AccountName, name));

        Assert.Equal(new SidLookupResult(SidLookupStatus.NameNotFound, null), result);
    }

    // Scenario: LDAP-001/S-88 실제 파일 감시가 변경을 알린다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-88")]
    [InlineData("overwrite")]
    [InlineData("rename-over")]
    [InlineData("delete")]
    public void Changed_FileModified_RaisedWithinFiveSeconds(string change)
    {
        var path = Path.Combine(_folder, "ldap-rules.json");
        File.WriteAllText(path, "first");
        using var watcher = new RuleFileWatcher(path);
        using var raised = new ManualResetEventSlim(false);
        watcher.Changed += (_, _) => raised.Set();
        watcher.Start();

        switch (change)
        {
            case "overwrite":
                File.WriteAllText(path, "second");
                break;
            case "rename-over":
                var temp = Path.Combine(_folder, "ldap-rules.json.tmp");
                File.WriteAllText(temp, "second");
                File.Move(temp, path, overwrite: true);
                break;
            default:
                File.Delete(path);
                break;
        }

        Assert.True(raised.Wait(TimeSpan.FromSeconds(5)), "5초 안에 변경 알림을 받지 못했습니다");
    }
}
