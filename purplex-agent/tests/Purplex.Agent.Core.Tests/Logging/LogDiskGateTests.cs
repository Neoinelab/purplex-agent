using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Logging;

/// <summary>디스크 사용률에 따라 로그 파일에 쓸 수 있는 줄(FR-PIPE-10).</summary>
public sealed class LogDiskGateTests
{
    private readonly ManualTimeProvider _clock = new();
    private readonly FakeDrive _drive;
    private readonly LogDiskGate _gate;

    public LogDiskGateTests()
    {
        _drive = new FakeDrive(_clock);
        _gate = new LogDiskGate(_drive, _clock);
    }

    [Theory]
    [InlineData(89, LogDiskRoom.All)]
    [InlineData(90, LogDiskRoom.WarningsOnly)]
    [InlineData(94, LogDiskRoom.WarningsOnly)]
    [InlineData(95, LogDiskRoom.None)]
    public void Room_ByUsage_NarrowsWhatIsWritten(int percent, LogDiskRoom expected)
    {
        _drive.UsePercent(percent);

        Assert.Equal(expected, _gate.Room());
    }

    [Fact]
    public void Room_DriveUnreadable_KeepsLogging()
    {
        _drive.Failure = new IOException("읽지 못함");

        Assert.Equal(LogDiskRoom.All, _gate.Room());
    }

    [Fact]
    public void Room_WithinOneSecond_ReadsTheDriveOnce()
    {
        _gate.Room();
        _drive.UsePercent(96);
        Assert.Equal(LogDiskRoom.All, _gate.Room());

        _clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(LogDiskRoom.None, _gate.Room());
        Assert.Equal(2, _drive.ReadTimes.Count);
    }
}
