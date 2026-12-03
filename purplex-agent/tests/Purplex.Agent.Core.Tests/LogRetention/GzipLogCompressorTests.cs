using System.Text;
using Purplex.Agent.Core.LogRetention;
using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.RetentionSamples;

namespace Purplex.Agent.Core.Tests.LogRetention;

/// <summary>
/// 실제 임시 폴더 위의 gzip 압축(LOG-001 BR-13~BR-18). 계약(Infrastructure.LogRetention): <c>LogFileStore()</c>와 시험용 <c>LogFileStore(Func&lt;Stream, CancellationToken, Stream&gt; wrapOutput)</c>
/// (임시 압축 파일에 쓰는 스트림을 감싼다). 압축은 라운드가 <c>Compress</c> 뒤에 <c>Remove(원본)</c>을 불러 끝낸다.
/// </summary>
public sealed class GzipLogCompressorTests
{
    private static readonly DateTime ModifiedUtc = new(2026, 11, 24, 23, 59, 58, DateTimeKind.Utc);

    private static byte[] RandomBytes(int length)
    {
        var bytes = new byte[length];
        new Random(42).NextBytes(bytes);
        return bytes;
    }

    // Scenario: LOG-001/S-12 압축하면 .gz를 풀었을 때 원본과 바이트가 같고 고친 시각이 같으며 원본은 지워진다
    [Fact]
    [Trait("Scenario", "LOG-001/S-12")]
    public void Run_AgeEightFile_GzipRoundTripsKeepsTimeAndRemovesOriginal()
    {
        using var rig = new RealRetentionRig();
        var text = string.Concat(Enumerable.Range(0, 1000).Select(index => $"2026-11-24 12:00:00 [INF] 한글 로그 줄 {index}\n"));
        var path = rig.Write("agent-20261124.log", text);
        File.SetLastWriteTimeUtc(path, ModifiedUtc);
        var original = File.ReadAllBytes(path);

        rig.Run();

        var gz = rig.PathOf("agent-20261124.log.gz");
        Assert.Equal(original, Unzip(gz));
        Assert.Equal(ModifiedUtc, File.GetLastWriteTimeUtc(gz));
        Assert.Equal(["agent-20261124.log.gz"], rig.FileNames());
    }

    // Scenario: LOG-001/S-13 20,971,520바이트 파일도 조각으로 압축해 원본과 같게 풀린다
    [Fact]
    [Trait("Scenario", "LOG-001/S-13")]
    public void Run_TwentyMegabyteFile_RoundTripsAndRemovesOriginal()
    {
        using var rig = new RealRetentionRig();
        var original = RandomBytes(20_971_520);
        rig.Write("agent-20261120.log", original);

        rig.Run();

        Assert.Equal(original, Unzip(rig.PathOf("agent-20261120.log.gz")));
        Assert.False(File.Exists(rig.PathOf("agent-20261120.log")));
    }

    // Scenario: LOG-001/S-14 같은 이름의 .gz가 이미 있으면 원본으로 다시 만들어 덮어쓴다
    [Fact]
    [Trait("Scenario", "LOG-001/S-14")]
    public void Run_GzAlreadyExists_OverwritesFromOriginal()
    {
        using var rig = new RealRetentionRig();
        rig.Write("agent-20261120.log", "새 내용");
        rig.Write("agent-20261120.log.gz", "깨진 옛 파일");

        rig.Run();

        Assert.Equal("새 내용", Encoding.UTF8.GetString(Unzip(rig.PathOf("agent-20261120.log.gz"))));
        Assert.Equal(["agent-20261120.log.gz"], rig.FileNames());
    }

    // Scenario: LOG-001/S-15 압축 도중 실패하면 임시 압축 파일이 남지 않고 원본과 기존 .gz가 그대로이다
    [Theory]
    [Trait("Scenario", "LOG-001/S-15")]
    [InlineData("io")]
    [InlineData("stop")]
    public void Run_FailureAfterOneMegabyte_LeavesOriginalAndOldGzUntouched(string failure)
    {
        using var stop = new CancellationTokenSource();
        Action fault = failure == "io" ? () => throw new IOException("디스크 가득 참") : stop.Cancel;
        using var rig = new RealRetentionRig((output, _) => new FaultyOutputStream(output, 1_048_576, fault));
        var original = RandomBytes(4_194_304);
        rig.Write("agent-20261120.log", original);
        WriteGzip(rig.PathOf("agent-20261120.log.gz"), "옛 압축");

        var result = rig.Run(stop.Token);

        Assert.Equal(["agent-20261120.log", "agent-20261120.log.gz"], rig.FileNames());
        Assert.Equal(original, File.ReadAllBytes(rig.PathOf("agent-20261120.log")));
        Assert.Equal("옛 압축", Encoding.UTF8.GetString(Unzip(rig.PathOf("agent-20261120.log.gz"))));
        if (failure == "io")
        {
            Assert.Equal(1, result.Failed);
            Assert.Equal(["로그 파일을 압축하지 못했습니다: agent-20261120.log (IOException)"], rig.Log.Warnings);
        }
        else
        {
            Assert.True(result.Stopped);
            Assert.Equal(0, result.Failed);
            Assert.Empty(rig.Log.All);
        }
    }

    // Scenario: LOG-001/S-18 다른 프로그램이 쓰려고 열어 둔 파일은 경고 없이 건너뛰고 닫힌 뒤 다음 회차에 압축한다
    [Fact]
    [Trait("Scenario", "LOG-001/S-18")]
    public void Run_FileOpenForWriting_SkipsWithoutWarningThenCompressesNextRound()
    {
        using var rig = new RealRetentionRig();
        var path = rig.Write("agent-20261124.log", "쓰는 중인 로그\n");
        var held = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read);

        RetentionRoundResult first;
        try
        {
            first = rig.Run();
        }
        finally
        {
            held.Dispose();
        }

        Assert.Equal(1, first.Skipped);
        Assert.Empty(rig.Log.All);
        rig.Run();
        Assert.Equal(["agent-20261124.log.gz"], rig.FileNames());
    }
}
