using System.Security.AccessControl;
using System.Security.Principal;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Infrastructure.Wal;

/// <summary>새로 만든 WAL 폴더의 권한(PIPE-001 BR-11). 실제 임시 폴더에 쓴다.</summary>
public sealed class WalFolderTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static List<string> FullControlAccounts(DirectorySecurity security) =>
        [.. security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
            .Where(rule => rule.AccessControlType == AccessControlType.Allow && rule.FileSystemRights.HasFlag(FileSystemRights.FullControl))
            .Select(rule => rule.IdentityReference.Value).Distinct().Order(StringComparer.Ordinal)];

    // Scenario: PIPE-001/S-24 새로 만든 WAL 폴더는 SYSTEM과 Administrators만 쓸 수 있다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-24")]
    public async Task Write_FirstEventIntoMissingFolder_CreatesProtectedFolderForGivenAccountsOnly()
    {
        var folder = _temp.PathOf("ldap-queue");
        await using var rig = new WalRig(new WalRigSetup { Folder = folder });

        rig.Write(WalSamples.Ldap("E1"));

        var security = new DirectoryInfo(folder).GetAccessControl();
        var rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();
        Assert.True(security.AreAccessRulesProtected, "상위 폴더 권한을 물려받았습니다");
        Assert.All(rules, rule => Assert.False(rule.IsInherited, $"물려받은 규칙: {rule.IdentityReference}"));
        Assert.Equal(WalRig.Access.Accounts.Select(account => account.Value).Order(StringComparer.Ordinal), FullControlAccounts(security));
        Assert.Equal(WalRig.Access.Accounts.Count, rules.Select(rule => rule.IdentityReference.Value).Distinct().Count());
        Assert.Contains("S-1-5-18", FullControlAccounts(security));
        Assert.Contains("S-1-5-32-544", FullControlAccounts(security));
    }

    // Scenario: PIPE-001/S-24 새로 만든 WAL 폴더는 SYSTEM과 Administrators만 쓸 수 있다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-24")]
    public async Task Write_FolderAlreadyExists_LeavesItsPermissionsAlone()
    {
        var folder = _temp.CreateDirectory("ldap-queue");
        var before = new DirectoryInfo(folder).GetAccessControl().GetSecurityDescriptorSddlForm(AccessControlSections.Access);
        await using var rig = new WalRig(new WalRigSetup { Folder = folder });

        rig.Write(WalSamples.Ldap("E1"));

        Assert.Equal(1, rig.Wal.PendingCount);
        Assert.Equal(before, new DirectoryInfo(folder).GetAccessControl().GetSecurityDescriptorSddlForm(AccessControlSections.Access));
    }
}
