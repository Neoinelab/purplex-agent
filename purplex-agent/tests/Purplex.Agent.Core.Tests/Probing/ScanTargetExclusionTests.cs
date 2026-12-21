using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Core.Tests.Probing;

/// <summary>주입·조사에서 뺄 프로그램을 가리는 <see cref="ScanTarget.IsExcludedImage"/>.</summary>
public sealed class ScanTargetExclusionTests
{
    private static readonly ScanTarget Target = ScanTarget.FromHookPath(@"C:\pk\purplex-rpc.dll", 100, @"C:\pk\purplex-agent.exe");

    [Theory]
    [InlineData(@"C:\ProgramData\Microsoft\Windows Defender\Platform\4.18.2411.7-0\MpCmdRun.exe")]
    [InlineData(@"C:\Program Files\Windows Defender\MpCmdRun.exe")]
    [InlineData(@"c:\program files\windows defender\mpcmdrun.exe")]
    public void IsExcludedImage_DefenderCommandLine_ReturnsTrue(string path)
    {
        Assert.True(Target.IsExcludedImage(path));
    }

    [Fact]
    public void IsExcludedImage_SameNameOutsideDefenderFolder_ReturnsFalse()
    {
        Assert.False(Target.IsExcludedImage(@"C:\Temp\MpCmdRun.exe"));
    }

    [Fact]
    public void IsExcludedImage_OtherProgramInDefenderFolder_ReturnsFalse()
    {
        Assert.False(Target.IsExcludedImage(@"C:\Program Files\Windows Defender\MpClient.exe"));
    }

    [Fact]
    public void IsExcludedImage_AgentItself_ReturnsTrue()
    {
        Assert.True(Target.IsExcludedImage(@"C:\pk\purplex-agent.exe"));
    }

    [Fact]
    public void IsExcludedImage_UnknownPath_ReturnsFalse()
    {
        Assert.False(Target.IsExcludedImage(null));
    }
}
