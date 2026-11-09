using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Markers;

namespace Purplex.Agent.Core.Tests.Files;

/// <summary>
/// 표시 파일의 실제 바이트와 권한(4.1절, BR-41). 계약: <c>MarkerAccess.Production</c>은 SYSTEM과 Administrators만 전체 권한을 주고,
/// <c>MarkerAccess.With(SecurityIdentifier)</c>로 계정을 더한 값을 <c>new CrashMarkerFile(path, access)</c>에 넘길 수 있다.
/// 권한 없는 토큰은 SYSTEM·Administrators뿐인 임시 파일의 이름을 바꿀 수 없어서, 실제 쓰기 시험은 현재 계정을 더한 값을 쓴다.
/// </summary>
public sealed class CrashMarkerFileTests : IDisposable
{
    private const string SystemSid = "S-1-5-18";
    private const string AdministratorsSid = "S-1-5-32-544";

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    // Scenario: LDAP-002/S-52 표시 파일의 바이트와 권한이 4.1절·BR-41과 같다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-52")]
    public void Production_AllowedAccounts_AreExactlySystemAndAdministrators()
    {
        var accounts = MarkerAccess.Production.Accounts.Select(account => account.Value).Order(StringComparer.Ordinal).ToList();

        Assert.Equal([SystemSid, AdministratorsSid], accounts);
    }

    // Scenario: LDAP-002/S-52 표시 파일의 바이트와 권한이 4.1절·BR-41과 같다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-52")]
    public void Write_ConsecutiveStartsTwo_WritesSpecBytesWithProtectedAclAndNoTempFile()
    {
        var current = WindowsIdentity.GetCurrent().User!;
        var path = _folder.PathOf("ldap-start-marker.json");
        var file = new CrashMarkerFile(path, MarkerAccess.Production.With(current));

        file.Write(CrashMarkerFormat.Serialize(2, DateTimeOffset.UtcNow));

        var bytes = File.ReadAllBytes(path);
        Assert.NotEqual(0xEF, bytes[0]);
        Assert.Matches(
            new Regex("""^\{"schemaVersion":1,"consecutiveStarts":2,"lastStartAt":"\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(\.\d+)?Z"\}$"""),
            Encoding.UTF8.GetString(bytes));
        var security = new FileInfo(path).GetAccessControl();
        Assert.Equal(current, security.GetOwner(typeof(SecurityIdentifier)));
        Assert.True(security.AreAccessRulesProtected);
        AssertFullControlOnlyFor([SystemSid, AdministratorsSid, current.Value], security);
        Assert.Equal([path], Directory.GetFileSystemEntries(_folder.Root));
    }

    private static void AssertFullControlOnlyFor(IEnumerable<string> expectedSids, FileSecurity security)
    {
        var rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();
        Assert.All(rules, rule =>
        {
            Assert.Equal(AccessControlType.Allow, rule.AccessControlType);
            Assert.Equal(FileSystemRights.FullControl, rule.FileSystemRights);
        });
        var identities = rules.Select(rule => rule.IdentityReference.Value).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(expectedSids.Order(StringComparer.Ordinal).ToList(), identities);
    }
}
