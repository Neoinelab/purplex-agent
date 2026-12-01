using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Settings;

/// <summary>WAL과 Windows 이벤트 로그 설정 키 11개(PIPE-001 BR-70~BR-72, 4.7절).</summary>
public sealed class WalSettingsTests
{
    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"C:\ProgramData\PurpleXAgent",
        ProgramFilesDirectory = @"C:\Program Files\PurpleXAgent",
        MachineName = "DC01",
    };

    private static AgentSettingsResult Create(params (string Key, string Value)[] values) =>
        AgentSettingsFactory.Create(values.ToDictionary(pair => $"Agent:{pair.Key}", pair => (string?)pair.Value), Context);

    private static string Error(string key, string value, string allowed) =>
        $"설정 오류: Agent:{key} 값 '{value}'이(가) 올바르지 않습니다 (허용: {allowed})";

    // Scenario: PIPE-001/S-62 새 키가 없으면 기본값을 쓴다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-62")]
    public void Create_NoWalKeys_UsesDefaults()
    {
        var result = Create();

        Assert.Empty(result.Errors);
        var settings = result.Settings!;
        Assert.Equal(@"C:\ProgramData\PurpleXAgent\ldap-queue", settings.QueueDirectory);
        Assert.Equal(@"C:\ProgramData\PurpleXAgent\rpc-queue", settings.RpcQueueDirectory);
        Assert.Equal(
            (95, 32768, 256, 20, 500, 10000, 1024, 1000),
            (settings.MaxDiskUsagePercent, settings.FasterLogProducerCapacity, settings.FasterLogCommitBatchSize, settings.FasterLogCommitIntervalMs,
                settings.FasterLogMaxRecordBytes, settings.FasterLogFailurePendingThreshold, settings.FasterLogSegmentSizeMB, settings.FasterLogConsumerRetryMs));
        Assert.False(settings.WriteToEventLog);
    }

    // Scenario: PIPE-001/S-63 허용 밖의 값은 설정 오류다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-63")]
    [InlineData("MaxDiskUsagePercent", "0", "1~100 정수")]
    [InlineData("MaxDiskUsagePercent", "101", "1~100 정수")]
    [InlineData("FasterLogProducerCapacity", "1048577", "1~1048576 정수")]
    [InlineData("FasterLogCommitBatchSize", "0", "1~65536 정수")]
    [InlineData("FasterLogCommitIntervalMs", "10001", "1~10000 정수")]
    [InlineData("FasterLogMaxRecordBytes", "127", "128~65535 정수")]
    [InlineData("FasterLogMaxRecordBytes", "65536", "128~65535 정수")]
    [InlineData("FasterLogFailurePendingThreshold", "0", "1~100000000 정수")]
    [InlineData("FasterLogSegmentSizeMB", "4097", "1~4096 정수")]
    [InlineData("FasterLogConsumerRetryMs", "99", "100~600000 정수")]
    [InlineData("WriteToEventLog", "yes", "true, false")]
    [InlineData("QueueDirectory", "queue", "빈 값이 아닌 절대 경로")]
    public void Create_ValueOutOfRange_ReportsError(string key, string value, string allowed)
    {
        var result = Create((key, value));

        Assert.Null(result.Settings);
        Assert.Equal([Error(key, value, allowed)], result.Errors);
    }

    // Scenario: PIPE-001/S-64 FASTER 전용 키는 모르는 키로 경고한다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-64")]
    public void Create_FasterOnlyKeys_AreUnknownWithoutError()
    {
        var result = Create(("FasterLogPageSizeMB", "1"), ("FasterLogMemorySizeMB", "64"), ("FasterLogMaxRecordBytes", "500"));

        Assert.Empty(result.Errors);
        Assert.Equal(["Agent:FasterLogMemorySizeMB", "Agent:FasterLogPageSizeMB"], result.UnknownKeys.Order(StringComparer.Ordinal));
    }

    // Scenario: PIPE-001/S-65 두 WAL 폴더는 같은 폴더일 수 없다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-65")]
    [InlineData(@"C:\Data\rpc-queue", null)]
    [InlineData(@"C:\DATA\Queue\", @"설정 오류: Agent:RpcQueueDirectory 값 'C:\DATA\Queue\'이(가) 올바르지 않습니다 (허용: QueueDirectory와 다른 절대 경로)")]
    public void Create_RpcQueueDirectory_MustDifferFromLdapFolder(string rpcFolder, string? error)
    {
        var result = Create(("QueueDirectory", @"C:\Data\queue"), ("RpcQueueDirectory", rpcFolder));

        Assert.Equal(error is null ? [] : [error], result.Errors);
        Assert.Equal(error is null, result.Settings is not null);
    }
}
