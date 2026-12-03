using System.Globalization;
using Purplex.Agent.Core.LogRetention;
using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.RetentionSamples;

namespace Purplex.Agent.Core.Tests.LogRetention;

/// <summary>
/// 적극 정리(LOG-001 BR-10, BR-21~BR-27). 계약(Core.LogRetention): <c>RetentionDrives.Group(mainFolder, sentFolder)</c>는 <c>DriveGroup(Root, Folders)</c> 목록(주 로그 폴더 쪽이 앞),
/// <c>LogRetentionRound.Run(today, stop)</c>이 사용률을 <c>IFolderDriveUsage.Read(folder)</c>로 구한다. 로그 문구는 스펙 4.4절 그대로다.
/// </summary>
public sealed class AggressivePlanTests
{
    private const string L604 = "로그 드라이브 사용률이 기준 이상이라 오래된 로그부터 압축하고 지웁니다 (C:\\, 사용률 96%, 기준 95%)";
    private const string L605 = "로그를 정리했지만 로그 드라이브 사용률이 아직 기준 이상입니다 (C:\\, 사용률 96%, 기준 95%)";
    private const string L606 = "로그 드라이브 사용률이 기준 아래로 내려갔습니다 (C:\\, 사용률 90%, 기준 95%)";

    private static string GzName(int age) =>
        $"agent-{Today.AddDays(-age).ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log.gz";

    // Scenario: LOG-001/S-10 오늘과 미래 날짜의 파일은 보통 정리와 적극 정리 모두 건드리지 않는다
    [Theory]
    [Trait("Scenario", "LOG-001/S-10")]
    [InlineData("50")]
    [InlineData("99,99,99")]
    public void Run_TodayAndFutureFiles_AreNeverCompressedOrDeleted(string usage)
    {
        var rig = new RetentionRig(new RetentionPolicy { RetentionDays = 1, CompressAfterDays = 1 });
        rig.Main("agent-20261202.log", "agent-20261205.log");
        rig.Drive.Script([.. usage.Split(',').Select(int.Parse)]);

        rig.Run();

        Assert.Empty(rig.Store.Compressed);
        Assert.Empty(rig.Store.Removed);
    }

    // Scenario: LOG-001/S-23 경로 뿌리가 같은 두 폴더는 한 드라이브로 합쳐 다룬다
    [Theory]
    [Trait("Scenario", "LOG-001/S-23")]
    [InlineData(@"C:\ProgramData\PurpleXAgent\logs", @"C:\ProgramData\PurpleXAgent\sent-logs", @"C:\=2")]
    [InlineData(@"c:\Logs", @"C:\ProgramData\PurpleXAgent\sent-logs", @"C:\=2")]
    [InlineData(@"D:\PurplexLogs", @"C:\ProgramData\PurpleXAgent\sent-logs", @"D:\=1, C:\=1")]
    public void Group_FolderRoots_MergesSameDrive(string logs, string sent, string expected)
    {
        var groups = RetentionDrives.Group(logs, sent);

        Assert.Equal(expected, string.Join(", ", groups.Select(group => $"{group.Root.ToUpperInvariant()}={group.Folders.Count}")));
    }

    // Scenario: LOG-001/S-24 기준 이상이면 나이 1 이상을 모두 압축하고, 그것으로 기준 아래가 되면 지우지 않는다
    [Fact]
    [Trait("Scenario", "LOG-001/S-24")]
    public void Run_OverThreshold_CompressesAgeOneOrMoreAndStopsWhenBelow()
    {
        var rig = new RetentionRig();
        rig.Main("agent-20261125.log", "agent-20261201.log", "agent-20261202.log").Sent("ldap-sent-20261130.log");
        rig.Drive.Script(96, 90);

        rig.Run();

        Assert.Equal(["agent-20261125.log", "ldap-sent-20261130.log", "agent-20261201.log"], rig.CompressedNames());
        Assert.Equal(rig.CompressedNames(), rig.RemovedNames());
        Assert.True(rig.Store.Has(MainFolder, "agent-20261202.log"));
        Assert.Equal(1, rig.CountOfLog(L604));
        Assert.Equal(1, rig.CountOfLog(L606));
    }

    // Scenario: LOG-001/S-25 압축으로 부족하면 오래된 것부터 하나씩 지우고 지울 때마다 다시 확인해 기준 아래에서 멈춘다
    [Fact]
    [Trait("Scenario", "LOG-001/S-25")]
    public void Run_CompressionNotEnough_DeletesOldestOneByOneAndStopsBelow()
    {
        var rig = new RetentionRig();
        rig.Main("agent-20261103.log.gz", "agent-20261104.log.gz", "agent-20261105.log.gz", "agent-20261106.log.gz", "agent-20261202.log");
        rig.Drive.Script(97, 97, 96, 95, 94);

        rig.Run();

        Assert.Equal(["agent-20261103.log.gz", "agent-20261104.log.gz", "agent-20261105.log.gz"], rig.RemovedNames());
        Assert.True(rig.Store.Has(MainFolder, "agent-20261106.log.gz"));
        Assert.True(rig.Store.Has(MainFolder, "agent-20261202.log"));
        Assert.Equal(5, rig.Drive.Reads);
    }

    // Scenario: LOG-001/S-26 후보를 다 써도 기준 이상이면 L605를 남기고, 같은 상태가 이어지는 동안 다시 남기지 않는다
    [Fact]
    [Trait("Scenario", "LOG-001/S-26")]
    public void Run_CandidatesExhaustedStillOver_LogsEachStateChangeOnce()
    {
        var rig = new RetentionRig();
        rig.Main("agent-20261130.log.gz", "agent-20261202.log");
        rig.Drive.Script(96);

        rig.Run();

        Assert.False(rig.Store.Has(MainFolder, "agent-20261130.log.gz"));
        Assert.True(rig.Store.Has(MainFolder, "agent-20261202.log"));
        Assert.Equal((1, 1, 0), (rig.CountOfLog(L604), rig.CountOfLog(L605), rig.CountOfLog(L606)));

        rig.Run();

        Assert.Equal((1, 1, 0), (rig.CountOfLog(L604), rig.CountOfLog(L605), rig.CountOfLog(L606)));

        rig.Drive.Script(90);
        rig.Run();

        Assert.Equal((1, 1, 1), (rig.CountOfLog(L604), rig.CountOfLog(L605), rig.CountOfLog(L606)));
    }

    // Scenario: LOG-001/S-27 사용률을 구하지 못하면 적극 정리를 하지 않고 L607을 한 번만 남긴다
    [Theory]
    [Trait("Scenario", "LOG-001/S-27")]
    [InlineData("io", "로그 드라이브 사용률을 구하지 못해 적극 정리를 하지 않습니다 (C:\\): IOException")]
    [InlineData("zero", "로그 드라이브 사용률을 구하지 못해 적극 정리를 하지 않습니다 (C:\\): 전체 용량 0")]
    public void Run_UsageUnknown_SkipsAggressiveCleanupAndWarnsOnce(string failure, string log)
    {
        var rig = new RetentionRig();
        rig.Main("agent-20261101.log", "agent-20261130.log");
        if (failure == "io")
        {
            rig.Drive.FailWith(new IOException());
        }
        else
        {
            rig.Drive.ReturnEmptyTotal();
        }

        rig.Run();
        rig.Run();

        Assert.False(rig.Store.Has(MainFolder, "agent-20261101.log"));
        Assert.True(rig.Store.Has(MainFolder, "agent-20261130.log"));
        Assert.Equal(1, rig.Log.Warnings.Count(line => line == log));
    }

    // Scenario: LOG-001/S-28 한 회차에서 사용률 구하기는 후보 수 + 2번을 넘지 않고 폴더 목록은 한 번만 읽는다
    [Fact]
    [Trait("Scenario", "LOG-001/S-28")]
    public void Run_ManyCandidates_ReadsUsageAtMostCandidatesPlusTwoAndListsOnce()
    {
        var rig = new RetentionRig();
        rig.Main([.. Enumerable.Range(1, 40).Select(GzName)]).Main("agent-20261202.log");
        rig.Drive.Script(99);

        rig.Run();

        Assert.Equal(40, rig.RemovedNames().Count(name => name.EndsWith(".log.gz", StringComparison.Ordinal)));
        Assert.True(rig.Store.Has(MainFolder, "agent-20261202.log"));
        Assert.Equal(32, rig.Drive.Reads);
        Assert.InRange(rig.Drive.Reads, 0, 42);
        Assert.Equal((1, 1), (rig.Store.ListCalls(MainFolder), rig.Store.ListCalls(SentFolder)));
    }
}
