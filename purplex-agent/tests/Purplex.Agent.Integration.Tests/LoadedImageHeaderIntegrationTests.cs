using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Injection.Processes;

namespace Purplex.Agent.Integration.Tests;

public sealed class LoadedImageHeaderIntegrationTests
{
    // Scenario: LDAP-002/S-84 실제 프로세스에 올라간 DLL의 빌드 정보는 디스크 파일과 같다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-84")]
    public void ReadHeader_CurrentProcess_MatchesFileOnDisk()
    {
        var header = new WindowsLoadedImageReader("kernel32.dll").ReadHeader(Environment.ProcessId);
        var file = File.ReadAllBytes(Path.Combine(Environment.SystemDirectory, "kernel32.dll"));

        Assert.Equal(0, header.ErrorCode);
        Assert.NotNull(header.Bytes);
        var loaded = PeImageReader.ReadBuild(header.Bytes);
        Assert.NotNull(loaded);
        Assert.Equal(PeImageReader.ReadBuild(file), loaded);
    }

    [Fact]
    [Trait("Scenario", "LDAP-002/S-84")]
    public void ReadHeader_ModuleNotLoaded_ReturnsModuleNotFound()
    {
        var header = new WindowsLoadedImageReader("purplex-not-loaded.dll").ReadHeader(Environment.ProcessId);

        Assert.Null(header.Bytes);
        Assert.Equal(126, header.ErrorCode);
    }
}
