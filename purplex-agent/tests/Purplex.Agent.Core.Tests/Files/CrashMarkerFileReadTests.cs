using System.Security.Principal;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Markers;

namespace Purplex.Agent.Core.Tests.Files;

/// <summary>
/// 표시 파일 읽기의 소유자 확인(BR-45). 소유자가 SYSTEM·Administrators가 아니면 <c>MarkerFileRead.OwnerAllowed</c>가 false여야 한다.
/// 시험 계정을 더한 접근 값(<c>MarkerAccess.Production.With(현재 계정)</c>)으로 쓴 파일은 소유자가 현재 계정이라 허용 목록 밖이다.
/// 접근 값에 더한 계정은 소유자 허용을 넓히지 않는다(운영 소유자 규칙은 SYSTEM·Administrators로 고정).
/// </summary>
public sealed class CrashMarkerFileReadTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private CrashMarkerFile FileWithCurrentUserAccess(string name) =>
        new(_folder.PathOf(name), MarkerAccess.Production.With(WindowsIdentity.GetCurrent().User!));

    // Scenario: LDAP-002/S-46 소유자가 다른 표시는 무시하고 새로 쓴다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-46")]
    public void Read_FileOwnedByAccountOutsideAllowedList_ReportsOwnerNotAllowedWithBytes()
    {
        var file = FileWithCurrentUserAccess("marker.json");
        var written = CrashMarkerFormat.Serialize(3, DateTimeOffset.UtcNow);
        file.Write(written);

        var read = file.Read();

        Assert.False(read.OwnerAllowed);
        Assert.Equal(written, read.Bytes);
    }

    // Scenario: LDAP-002/S-46 소유자가 다른 표시는 무시하고 새로 쓴다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-46")]
    public void Read_FileMissing_ReturnsNoBytes()
    {
        var file = FileWithCurrentUserAccess("missing.json");

        var read = file.Read();

        Assert.Null(read.Bytes);
    }
}
