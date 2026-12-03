using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.LogRetention;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.LogRetention;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 서비스 모드 호스트가 배경에서 한 시간마다 오래된 로그를 압축하고 지운다(LOG-001 BR-28~BR-32, BR-34).
/// 대체: 드라이브 용량(<c>IFolderDriveUsage</c>), 시계, 포털. 파일은 임시 ProgramData의 실제 파일이다. 오늘은 2026-12-02.
/// </summary>
public sealed class LogCleanupFeature
{
    private const string OldName = "agent-20261023.log";
    private static readonly string[] SideFiles = ["agent-notes.log", "notes.gz.tmp", @"old\agent-20261001.log"];
    private static readonly string[] BothNames = ["agent-20261124.log", "agent-20261123.log"];
    private static readonly DateTime OldTime = new(2026, 10, 23, 0, 0, 0, DateTimeKind.Utc);

    // Scenario: LOG-001/S-06 정리 대상이 아닌 파일과 하위 폴더는 한 바이트도 바뀌지 않는다
    [Fact]
    [Trait("Scenario", "LOG-001/S-06")]
    public async Task Round_NonTargetFiles_AreNotTouched()
    {
        // Given
        using var rig = new LogCleanupRig();
        LogCleanupRig.Write(rig.LogsFolder, OldName, "대상", OldTime);
        var untouched = SideFiles
            .Select(name => LogCleanupRig.Write(rig.LogsFolder, name, "손대면 안 됨 " + name, OldTime)).ToList();
        await rig.StartAsync();
        // When
        rig.AdvanceSeconds(61);
        // Then
        Assert.True(LogCleanupRig.WaitUntil(() => !File.Exists(Path.Combine(rig.LogsFolder, OldName))));
        foreach (var path in untouched)
        {
            Assert.Equal("손대면 안 됨 " + path[(rig.LogsFolder.Length + 1)..], File.ReadAllText(path));
            Assert.Equal(OldTime, File.GetLastWriteTimeUtc(path));
        }
    }

    // Scenario: LOG-001/S-16 이름을 바꾼 뒤 원본을 지우지 못하면 다음 회차가 다시 압축하고 원본을 지운다
    [Fact]
    [Trait("Scenario", "LOG-001/S-16")]
    public async Task Round_OriginalRemovalDenied_NextRoundCompressesAgainAndRemoves()
    {
        // Given
        using var store = new WrappedLogFileStore(new LogFileStore());
        store.FailFirstRemove("agent-20261124.log", StoreResult.Failed("UnauthorizedAccessException"));
        using var rig = new LogCleanupRig(new LogCleanupRigOptions { Store = store });
        var original = LogCleanupRig.Write(rig.LogsFolder, "agent-20261124.log", "원본 내용 한글\n");
        var gz = original + ".gz";
        await rig.StartAsync();
        // When
        rig.AdvanceSeconds(61);
        // Then
        const string Warning = "로그 파일을 지우지 못했습니다: agent-20261124.log (UnauthorizedAccessException)";
        Assert.True(LogCleanupRig.WaitUntil(() => File.Exists(gz) && rig.Portal.Log.CountOf("WRN", Warning) == 1));
        Assert.True(File.Exists(original));
        rig.AdvanceSeconds(3600);
        Assert.True(LogCleanupRig.WaitUntil(() => !File.Exists(original)));
        Assert.Equal(["agent-20261124.log.gz"], Directory.GetFiles(rig.LogsFolder).Select(path => Path.GetFileName(path)));
        Assert.Equal("원본 내용 한글\n", System.Text.Encoding.UTF8.GetString(RetentionSamples.Unzip(gz)));
        Assert.Equal(1, rig.Portal.Log.CountOf("WRN", Warning));
    }

    // Scenario: LOG-001/S-29 정리 작업은 서비스 모드 호스트에서만 만든다
    [Theory]
    [Trait("Scenario", "LOG-001/S-29")]
    [InlineData("service", false)]
    [InlineData("console", true)]
    [InlineData("other-account", true)]
    public async Task Start_HostKinds_OnlyServiceModeHostCleans(string host, bool fileRemains)
    {
        // Given
        using var rig = new LogCleanupRig(new LogCleanupRigOptions { IsService = host != "console", Account = host == "other-account" ? "NETWORK SERVICE" : "SYSTEM" });
        var path = LogCleanupRig.Write(rig.LogsFolder, OldName, "대상", OldTime);
        await rig.StartAsync();
        // When
        rig.AdvanceSeconds(61);
        // Then
        if (fileRemains)
        {
            Thread.Sleep(300);
            Assert.True(File.Exists(path));
        }
        else
        {
            Assert.True(LogCleanupRig.WaitUntil(() => !File.Exists(path)));
        }
    }

    // Scenario: LOG-001/S-29 정리 작업은 서비스 모드 호스트에서만 만든다
    [Fact]
    [Trait("Scenario", "LOG-001/S-29")]
    public async Task ValidateCommand_DoesNotCleanLogs()
    {
        // Given
        using var harness = AgentHarness.WithRulesLibrary();
        var folder = Path.Combine(harness.ProgramDataDirectory, "logs");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, OldName);
        File.WriteAllText(path, "대상");
        // When
        await harness.RunAsync("validate");
        // Then
        Assert.True(File.Exists(path));
    }

    // Scenario: LOG-001/S-30 첫 회차는 시작 60초 뒤, 다음 회차는 앞 회차가 끝난 때부터 3,600초 뒤이다
    [Fact]
    [Trait("Scenario", "LOG-001/S-30")]
    public async Task Start_RoundTakingFiveSeconds_RunsAtSixtyThenAfterEachEnd()
    {
        // Given
        using var store = new WrappedLogFileStore(new LogFileStore()) { SentListDelay = TimeSpan.FromSeconds(5) };
        using var rig = new LogCleanupRig(new LogCleanupRigOptions { Store = store });
        store.Clock = rig.Clock;
        var start = rig.Clock.GetUtcNow();
        await rig.StartAsync();
        // When
        rig.AdvanceSeconds(7300);
        // Then
        Assert.True(LogCleanupRig.WaitUntil(() => store.SentListSpans.Count >= 3));
        var spans = store.SentListSpans;
        Assert.Equal([60, 3665, 7270], spans.Select(span => (int)(span.Start - start).TotalSeconds).Take(3));
        Assert.True(spans[0].End <= spans[1].Start && spans[1].End <= spans[2].Start);
    }

    // Scenario: LOG-001/S-31 첫 회차가 막혀 있어도 호스트 시작과 다른 배경 작업은 기다리지 않는다
    [Fact]
    [Trait("Scenario", "LOG-001/S-31")]
    public async Task Start_FirstRoundBlocked_HostAndHealthJudgeKeepRunning()
    {
        // Given
        using var gate = new ManualResetEventSlim(false);
        using var store = new WrappedLogFileStore(new LogFileStore()) { ListGate = gate };
        using var rig = new PortalRig(new PortalRigOptions
        {
            Mode = "Ldap",
            StartAt = HealthSamples.StartedAt,
            Customize = services => services.AddSingleton<ILogFileStore>(store),
        });
        // When
        await rig.StartAsync();
        rig.Get<IProtectionEventSink>().OnProtectionAdded();
        var stamps = new List<string?> { WaitStamp(rig, 0) };
        rig.AdvanceSeconds(30);
        stamps.Add(WaitStamp(rig, 30));
        rig.AdvanceSeconds(31);
        stamps.Add(WaitStamp(rig, 60));
        // Then
        Assert.True(LogCleanupRig.WaitUntil(() => store.ListEntered.IsSet));
        Assert.Equal(["2026-12-01T08:00:00Z", "2026-12-01T08:00:30Z", "2026-12-01T08:01:00Z"], stamps);
    }

    // Scenario: LOG-001/S-32 보낸 이벤트 기록을 꺼 두어도 남은 기록 파일을 정리한다
    [Fact]
    [Trait("Scenario", "LOG-001/S-32")]
    public async Task Round_SentEventLogDisabled_StillCleansSentLogs()
    {
        // Given
        using var rig = new LogCleanupRig(new LogCleanupRigOptions { Settings = new Dictionary<string, string> { ["SentEventLogEnabled"] = "false" } });
        LogCleanupRig.Write(rig.SentFolder, "ldap-sent-20261101.log", "나이 31");
        LogCleanupRig.Write(rig.SentFolder, "rpc-sent-20261124.log", "나이 8");
        await rig.StartAsync();
        // When
        rig.AdvanceSeconds(61);
        // Then
        Assert.True(LogCleanupRig.WaitUntil(() => File.Exists(Path.Combine(rig.SentFolder, "rpc-sent-20261124.log.gz"))));
        Assert.False(File.Exists(Path.Combine(rig.SentFolder, "ldap-sent-20261101.log")));
    }

    // Scenario: LOG-001/S-35 압축 도중 서비스가 멈추면 압축을 그만두고 임시 압축 파일을 지우며 요약을 남기지 않는다
    [Fact]
    [Trait("Scenario", "LOG-001/S-35")]
    public async Task Stop_DuringCompression_DropsTemporaryFileAndLogsNoSummary()
    {
        // Given
        using var entered = new ManualResetEventSlim(false);
        using var store = new WrappedLogFileStore(new LogFileStore((output, token) => new BlockingOutputStream(output, entered, token)));
        using var rig = new LogCleanupRig(new LogCleanupRigOptions { Store = store });
        var files = BothNames.ToDictionary(name => name, name => LogCleanupRig.Write(rig.LogsFolder, name, "내용 " + name));
        await rig.StartAsync();
        rig.AdvanceSeconds(61);
        Assert.True(LogCleanupRig.WaitUntil(() => entered.IsSet));
        // When
        var stop = rig.Host.BeginStop();
        rig.Host.FinishStop(stop);
        // Then
        Assert.Equal(["agent-20261123.log", "agent-20261124.log"], Directory.GetFiles(rig.LogsFolder).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal));
        Assert.All(files, pair => Assert.Equal("내용 " + pair.Key, File.ReadAllText(pair.Value)));
        Assert.DoesNotContain(rig.Portal.Log.Infos, line => line.StartsWith("로그 정리를 마쳤습니다", StringComparison.Ordinal));
    }

    // Scenario: LOG-001/S-36 회차가 멈춤 알림에 답하지 않아도 멈춤은 5,000ms만 기다린다
    [Fact]
    [Trait("Scenario", "LOG-001/S-36")]
    public async Task Stop_RoundIgnoresStopRequest_WaitsFiveSecondsThenContinues()
    {
        // Given
        using var gate = new ManualResetEventSlim(false);
        using var store = new WrappedLogFileStore(new LogFileStore()) { RemoveGate = gate };
        using var rig = new LogCleanupRig(new LogCleanupRigOptions { Store = store });
        LogCleanupRig.Write(rig.LogsFolder, OldName, "대상", OldTime);
        await rig.StartAsync();
        rig.AdvanceSeconds(61);
        Assert.True(LogCleanupRig.WaitUntil(() => store.RemoveEntered.IsSet));
        // When
        var seconds = rig.Host.FinishStop(rig.Host.BeginStop());
        // Then
        Assert.InRange(seconds, 5, 7);
        Assert.Equal(1, rig.Host.Order.CountOf("consumer 멈춤"));
    }

    // Scenario: LOG-001/S-38 회차에서 예상하지 못한 예외가 나면 L608만 남기고 다음 회차는 주기대로 돈다
    [Fact]
    [Trait("Scenario", "LOG-001/S-38")]
    public async Task Round_UnexpectedException_LogsL608AndNextRoundStillRuns()
    {
        // Given
        using var store = new WrappedLogFileStore(new LogFileStore());
        store.FailFirstList(new InvalidOperationException("시험용 예외"));
        using var rig = new LogCleanupRig(new LogCleanupRigOptions { Store = store });
        var path = LogCleanupRig.Write(rig.LogsFolder, "agent-20261101.log", "나이 31");
        await rig.StartAsync();
        // When
        rig.AdvanceSeconds(61);
        Assert.True(LogCleanupRig.WaitUntil(() => rig.Portal.Log.CountOf("ERR", "로그 정리 중 오류가 났습니다: InvalidOperationException") == 1));
        rig.AdvanceSeconds(3700 - 61);
        // Then
        Assert.True(LogCleanupRig.WaitUntil(() => !File.Exists(path)));
        Assert.Equal(1, rig.Portal.Log.CountOf("ERR", "로그 정리 중 오류가 났습니다: InvalidOperationException"));
        Assert.DoesNotContain(rig.Portal.Reasons, reason => reason.Contains("로그", StringComparison.Ordinal) || reason.Contains("cleanup", StringComparison.OrdinalIgnoreCase));
    }

    private static string? WaitStamp(PortalRig rig, int seconds)
    {
        var expected = HealthSamples.StartedAt.AddSeconds(seconds).ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
        var path = Path.Combine(rig.Host.ProgramData, "agent-status.json");
        string? last = null;
        LogCleanupRig.WaitUntil(() =>
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllBytes(path));
                last = document.RootElement.GetProperty("timestamp").ToString();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                last = null;
            }

            return last == expected;
        });
        return last;
    }

    /// <summary>첫 쓰기에서 멈춤 요청을 기다리는 압축 출력(압축 쓰기가 막힌 상태 흉내).</summary>
    private sealed class BlockingOutputStream : Stream
    {
        private readonly Stream _inner;
        private readonly CancellationToken _stop;
        private readonly ManualResetEventSlim _entered;

        public BlockingOutputStream(Stream inner, ManualResetEventSlim entered, CancellationToken stop)
        {
            _inner = inner;
            _stop = stop;
            _entered = entered;
        }

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Flush() => _inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
        {
            _entered.Set();
            _stop.WaitHandle.WaitOne();
            _inner.Write(buffer, offset, count);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
