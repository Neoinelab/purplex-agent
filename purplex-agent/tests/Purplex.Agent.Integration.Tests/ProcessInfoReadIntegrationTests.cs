using System.Diagnostics;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Injection.Processes;

namespace Purplex.Agent.Integration.Tests;

/// <summary>
/// 실제 Windows에서 프로세스 정보를 읽는다(RPC-002 11절). 읽기만 하고 어떤 프로세스에도 쓰거나 주입하지 않는다.
/// 계약(Injection.Processes): <c>WindowsProcessInfoPort : IProcessInfoPort</c>는 public이고 인수 없는 생성자를 가진다.
/// </summary>
public sealed class ProcessInfoReadIntegrationTests
{
    // Scenario: RPC-002/S-43 프로세스 목록에 시험 자신이 있다
    [Fact]
    [Trait("Scenario", "RPC-002/S-43")]
    public void ListProcesses_ContainsTheTestProcess()
    {
        var port = new WindowsProcessInfoPort();

        var listing = port.ListProcesses(CancellationToken.None);

        Assert.Equal(0, listing.ErrorCode);
        var ownName = Path.GetFileName(Environment.ProcessPath);
        Assert.Contains(listing.Entries!, entry => entry.ProcessId == Environment.ProcessId && string.Equals(entry.ImageName, ownName, StringComparison.OrdinalIgnoreCase));
    }

    // Scenario: RPC-002/S-44 시험 자신의 모듈 목록에 rpcrt4.dll이 있다
    [Fact]
    [Trait("Scenario", "RPC-002/S-44")]
    public void ReadDetail_TestProcess_ModulesContainRpcRuntime()
    {
        var port = new WindowsProcessInfoPort();

        var detail = port.ReadDetail(Environment.ProcessId, CancellationToken.None);

        Assert.True(detail.Exists);
        Assert.NotNull(detail.Modules.Names);
        Assert.Contains(detail.Modules.Names, name => string.Equals(name, "rpcrt4.dll", StringComparison.OrdinalIgnoreCase));
    }

    // Scenario: RPC-002/S-45 32비트 시험 프로세스는 WOW64로 나온다
    [Fact]
    [Trait("Scenario", "RPC-002/S-45")]
    public void ReadDetail_ThirtyTwoBitProcess_IsWow64()
    {
        var port = new WindowsProcessInfoPort();
        var cmd32 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SysWOW64", "cmd.exe");
        using var child = Process.Start(new ProcessStartInfo(cmd32, "/k") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true })!;
        try
        {
            var detail = port.ReadDetail(child.Id, CancellationToken.None);

            Assert.True(detail.Exists);
            Assert.True(detail.IsWow64);
        }
        finally
        {
            child.Kill();
            child.WaitForExit();
        }
    }

    // Scenario: RPC-002/S-46 끝난 프로세스는 "프로세스가 없음"으로 나온다
    [Fact]
    [Trait("Scenario", "RPC-002/S-46")]
    public void ReadDetail_FinishedProcess_IsGone()
    {
        var port = new WindowsProcessInfoPort();
        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        using var child = Process.Start(new ProcessStartInfo(cmd, "/c exit") { UseShellExecute = false, CreateNoWindow = true })!;
        child.WaitForExit();

        var detail = port.ReadDetail(child.Id, CancellationToken.None);

        Assert.False(detail.Exists);
    }
}
