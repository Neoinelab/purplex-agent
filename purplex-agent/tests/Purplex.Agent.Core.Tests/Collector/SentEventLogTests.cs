using System.Text;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Collector;

namespace Purplex.Agent.Core.Tests.Collector;

/// <summary>보낸 이벤트 기록 파일(COLL-001 BR-69~BR-72). 대체 없음: 임시 폴더에 실제 파일을 쓴다.</summary>
public sealed class SentEventLogTests : IDisposable
{
    private const string MessageId = "3f2b8c1e-6a4d-4f0b-9c2e-7d1a5b6e8f90";
    private const string Node = "https://10.0.80.11:3030";
    private static readonly DateTimeOffset SentAt = new(2026, 11, 30, 1, 2, 3, 456, TimeSpan.Zero);

    private readonly TempFolder _folder = new();
    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _log = new();

    public SentEventLogTests()
    {
        _clock.SetUtcNow(SentAt);
    }

    private string Folder => Path.Combine(_folder.Root, "sent-logs");

    private string FileOf(string channel) =>
        Path.Combine(Folder, $"{channel}-sent-{TimeZoneInfo.ConvertTime(SentAt, _clock.LocalTimeZone):yyyyMMdd}.log");

    private SentEventLogFile Open(bool enabled, int diskPercent = 50)
    {
        var drive = new FakeDrive(_clock);
        drive.UsePercent(diskPercent);
        return new SentEventLogFile(new SentEventLogPlace(_folder.Root, enabled), new SentEventLogPorts(_clock, _log, new LogDiskGate(drive, _clock)));
    }

    private static SentEventRecord Record(CollectorChannel channel, string messageId, string eventType) =>
        new(SentAt, channel, messageId, eventType, Node);

    private static bool Wait(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(10));

    private static string ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, new UTF8Encoding(false));
        return reader.ReadToEnd();
    }

    // Scenario: COLL-001/S-54 보낸 LDAP·RPC 이벤트를 날짜별 파일에 한 줄씩 남긴다
    [Fact]
    [Trait("Scenario", "COLL-001/S-54")]
    public async Task Add_LdapAndRpcRecords_WritesOneLinePerChannelFileWithinOneSecond()
    {
        await using var file = Open(enabled: true);

        file.Add(Record(CollectorChannel.Ldap, MessageId, "LDAP_SEARCH_CALL"));
        file.Add(Record(CollectorChannel.Rpc, "9a8b7c6d-1e2f-4a3b-8c4d-5e6f7a8b9c0d", "RPC_CALL"));
        _clock.Advance(TimeSpan.FromMilliseconds(1000));

        Assert.True(Wait(() => File.Exists(FileOf("ldap")) && File.Exists(FileOf("rpc")) && ReadShared(FileOf("rpc")).Length > 0));
        Assert.Equal($"2026-11-30T01:02:03.456Z\t{MessageId}\tLDAP_SEARCH_CALL\t{Node}\n", ReadShared(FileOf("ldap")));
        Assert.Equal($"2026-11-30T01:02:03.456Z\t9a8b7c6d-1e2f-4a3b-8c4d-5e6f7a8b9c0d\tRPC_CALL\t{Node}\n", ReadShared(FileOf("rpc")));
        Assert.All(new[] { FileOf("ldap"), FileOf("rpc") }, path => Assert.NotEqual(0xEF, File.ReadAllBytes(path)[0]));
    }

    [Fact]
    public async Task Add_DiskAtNinetyPercent_WritesNothingAndWarnsOnce()
    {
        var file = Open(enabled: true, diskPercent: 90);

        file.Add(Record(CollectorChannel.Ldap, MessageId, "LDAP_SEARCH_CALL"));
        _clock.Advance(TimeSpan.FromMilliseconds(1000));
        file.Add(Record(CollectorChannel.Ldap, MessageId, "LDAP_SEARCH_CALL"));
        await file.DisposeAsync();

        Assert.False(File.Exists(FileOf("ldap")));
        Assert.Single(_log.Warnings, line => line.Contains("디스크 사용률이 90%", StringComparison.Ordinal));
    }

    // Scenario: COLL-001/S-55 기본값(false)이면 폴더와 파일을 만들지 않는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-55")]
    public async Task Add_Disabled_CreatesNoFolder()
    {
        var file = Open(enabled: false);

        file.Add(Record(CollectorChannel.Ldap, MessageId, "LDAP_SEARCH_CALL"));
        _clock.Advance(TimeSpan.FromMilliseconds(2000));
        await file.DisposeAsync();

        Assert.False(Directory.Exists(Folder));
    }

    // Scenario: COLL-001/S-56 보낸 이벤트만 남기고 기록 실패는 전송에 영향이 없다
    [Fact]
    [Trait("Scenario", "COLL-001/S-56")]
    public async Task Add_FileLockedThenReleased_WarnsOnceAndWritesDashForRawMessageId()
    {
        await using var file = Open(enabled: true);
        Directory.CreateDirectory(Folder);
        var path = FileOf("ldap");
        var warning = $"보낸 이벤트 기록을 쓰지 못했습니다: {path} (IOException)";

        using (new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            file.Add(Record(CollectorChannel.Ldap, string.Empty, "LDAP_SEARCH_CALL"));
            _clock.Advance(TimeSpan.FromMilliseconds(1000));
            Assert.True(Wait(() => _log.Warnings.Contains(warning)));
            file.Add(Record(CollectorChannel.Ldap, string.Empty, "LDAP_SEARCH_CALL"));
            _clock.Advance(TimeSpan.FromMilliseconds(1000));
            Thread.Sleep(200);
        }

        file.Add(Record(CollectorChannel.Ldap, string.Empty, "LDAP_MODIFY_CALL"));
        _clock.Advance(TimeSpan.FromMilliseconds(1000));

        Assert.True(Wait(() => ReadShared(path).Length > 0));
        Assert.Equal($"2026-11-30T01:02:03.456Z\t-\tLDAP_MODIFY_CALL\t{Node}\n", ReadShared(path));
        Assert.Equal(1, _log.Warnings.Count(line => line == warning));
    }

    public void Dispose() => _folder.Dispose();
}
