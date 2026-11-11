using System.Globalization;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>
/// RPC 파이프 입력이 만드는 로그의 빈도 제한(RPC-001 BR-66). 계약(Core.Logging): <c>RpcLogKind</c>(UnreadableLine, ConnectionPid, ForeignPid,
/// ManagementOverflow, HashCheck, Applied, Mismatch, Rejected, LargeSequence), <c>RpcLogGate(TimeProvider, IAgentLog)</c>, <c>IAgentLog For(RpcLogKind)</c>.
/// 시간은 <see cref="SettableClock"/>으로 옮기며 실제로 기다리지 않는다.
/// </summary>
public sealed class RpcLogRateTests
{
    private const string Dropped = "읽지 못한 이벤트 줄을 버렸습니다 (5바이트)";
    private const string Overflow = "RPC 관리 이벤트 버퍼가 가득 차 새 이벤트를 버렸습니다 (상한 1024개)";
    private const string HashWarning = "RPC 이벤트의 규칙 묶음 해시가 최근 문서와 다릅니다 ({0})";

    private static string WarningFor(string hash) => HashWarning.Replace("{0}", hash, StringComparison.Ordinal);
    private static readonly byte[] BadLine = "{\"x\":"u8.ToArray();

    private readonly SettableClock _clock = new();
    private readonly ListAgentLog _log = new();

    public static TheoryData<int[], string[]> Intervals => new()
    {
        { [0, 59], [Dropped] },
        { [0, 60], [Dropped, Dropped] },
        { [0, 30, 200], [Dropped, Dropped + " (앞선 60초 동안 1건 더)"] },
    };

    public static TheoryData<string, string> HashTexts => new()
    {
        { "x\ny", "x\\u000Ay" },
        { new string('h', 300), new string('h', 256) + "…" },
    };

    private RpcEventLineReader RpcReader() => new(new RpcLogGate(_clock, _log).For(RpcLogKind.UnreadableLine));

    // Scenario: RPC-001/S-63 읽지 못한 RPC 줄의 경고는 60초에 한 번만 남기고 남기지 않은 수를 다음 경고에 붙인다
    [Fact]
    [Trait("Scenario", "RPC-001/S-63")]
    public void TryRead_UnreadableLinesAtZeroTenTwentySixtyOne_LogsTwiceAndCountsEveryLine()
    {
        var reader = RpcReader();

        foreach (var second in new[] { 0, 10, 20 })
        {
            _clock.SetSeconds(second);
            reader.TryRead(BadLine, out _);
        }

        var countAfterTwenty = reader.FailedCount;
        _clock.SetSeconds(61);
        reader.TryRead(BadLine, out _);

        Assert.Equal(3, countAfterTwenty);
        Assert.Equal(4, reader.FailedCount);
        Assert.Equal([Dropped, Dropped + " (앞선 60초 동안 2건 더)"], _log.Warnings);
    }

    // Scenario: RPC-001/S-64 60초가 지났는지는 마지막 로그 시각부터 재고 남기지 않은 수가 0이면 아무것도 붙이지 않는다
    [Theory]
    [Trait("Scenario", "RPC-001/S-64")]
    [MemberData(nameof(Intervals))]
    public void TryRead_UnreadableLinesAtGivenTimes_MeasuresFromLastLogAndAppendsOnlyWhenSkipped(int[] seconds, string[] expected)
    {
        var reader = RpcReader();

        foreach (var second in seconds)
        {
            _clock.SetSeconds(second);
            reader.TryRead(BadLine, out _);
        }

        Assert.Equal(expected, _log.Warnings);
    }

    // Scenario: RPC-001/S-67 LDAP 파이프의 경고는 빈도 제한을 받지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-67")]
    public void TryRead_ThreeUnreadableLdapLinesAfterRpcWarning_LogsEveryLdapLineWithoutSuffix()
    {
        var rpc = RpcReader();
        var ldap = new LdapEventLineReader(_log);
        rpc.TryRead(BadLine, out _);

        for (var count = 0; count < 3; count++)
        {
            ldap.TryRead(BadLine, out _);
        }

        Assert.Equal(3, ldap.FailedCount);
        Assert.Equal([Dropped, Dropped, Dropped, Dropped], _log.Warnings);
    }

    // Scenario: RPC-001/S-68 관리 버퍼가 넘칠 때의 오류 로그도 60초에 한 번만 남긴다
    [Fact]
    [Trait("Scenario", "RPC-001/S-68")]
    public void Accept_ManagementLinesIntoFullBuffer_LogsErrorOncePerSixtySecondsAndCountsAll()
    {
        var gate = new RpcLogGate(_clock, _log);
        var intake = new RpcEventIntake(new RpcEventLineReader(gate.For(RpcLogKind.UnreadableLine)), new RpcIntakeLimits(100, 1024), gate);
        var connection = intake.OpenConnection(RpcEvents.DefaultProcessId);
        var line = RpcEvents.ManagementLine("config_updated", new RpcProcess("lsass.exe", RpcEvents.DefaultProcessId), new RpcPublishedDocument(1, RpcGatedFlow.Hash7, 2));
        for (var count = 0; count < 1024; count++)
        {
            connection.Accept(line);
        }

        foreach (var second in new[] { 0, 1, 2, 70 })
        {
            _clock.SetSeconds(second);
            connection.Accept(line);
        }

        Assert.Equal(1024, intake.ManagementCount);
        Assert.Equal(4, intake.FailedCount);
        Assert.Equal([Overflow, Overflow + " (앞선 60초 동안 2건 더)"], _log.Errors);
    }

    // Scenario: RPC-001/S-75 해시 확인 경고의 해시 글자도 다듬는다
    [Theory]
    [Trait("Scenario", "RPC-001/S-75")]
    [MemberData(nameof(HashTexts))]
    public void Check_UnknownHashWithControlOrLongText_WarnsWithTidiedHash(string hash, string shown)
    {
        var watch = RulesetHashWatch.ForRpc(_clock, new RpcLogGate(_clock, _log));
        watch.Remember(RpcGatedFlow.Hash7);

        watch.Check(hash);

        Assert.Equal([WarningFor(shown)], _log.Warnings);
    }

    // Scenario: RPC-001/S-76 해시 확인 경고는 해시가 달라도 종류 전체로 60초에 한 번만 남긴다
    [Fact]
    [Trait("Scenario", "RPC-001/S-76")]
    public void Receive_FourCallsWithDifferentHashes_QueuesAllButWarnsTwice()
    {
        var flow = new RpcGatedFlow(new EventMemoryQueue(1000));
        flow.Tracker.DocumentWritten(new RpcPublishedDocument(7, RpcGatedFlow.Hash7, 2));
        var hashes = new[] { (0, "1111111111111111"), (10, "2222222222222222"), (20, "3333333333333333"), (61, "4444444444444444") };

        foreach (var (second, hash) in hashes)
        {
            flow.Clock.SetSeconds(second);
            flow.Receive(RpcEvents.CallLine(rulesetHash: hash));
        }

        Assert.Equal(4, flow.Queue.Count);
        Assert.Equal(
            [
                WarningFor("1111111111111111"),
                WarningFor("4444444444444444") + " (앞선 60초 동안 2건 더)",
            ],
            flow.Log.Warnings);
    }

    // Scenario: RPC-001/S-77 같은 해시가 60초 안에 다시 오면 남기지 않은 건수에 세어 다음 경고 끝에 붙인다
    [Fact]
    [Trait("Scenario", "RPC-001/S-77")]
    public void Receive_FourCallsWithSameUnknownHash_QueuesAllAndAppendsSkippedCountToSecondWarning()
    {
        var flow = new RpcGatedFlow(new EventMemoryQueue(1000));
        flow.Tracker.DocumentWritten(new RpcPublishedDocument(7, RpcGatedFlow.Hash7, 2));
        const string hash = "1111111111111111";

        foreach (var second in new[] { 0, 10, 20, 61 })
        {
            flow.Clock.SetSeconds(second);
            flow.Receive(RpcEvents.CallLine(rulesetHash: hash));
        }

        Assert.Equal(4, flow.Queue.Count);
        Assert.Equal([WarningFor(hash), WarningFor(hash) + " (앞선 60초 동안 2건 더)"], flow.Log.Warnings);
    }

    // Scenario: RPC-001/S-78 60초 안에 서로 다른 해시가 많이 와도 경고는 한 줄이고 기억하는 해시는 많아야 1개이다
    [Fact]
    [Trait("Scenario", "RPC-001/S-78")]
    public void Receive_ThousandDifferentHashesWithinSixtySeconds_WarnsOnceAndRemembersAtMostOneHash()
    {
        var flow = new RpcGatedFlow(new EventMemoryQueue(2000));
        flow.Tracker.DocumentWritten(new RpcPublishedDocument(7, RpcGatedFlow.Hash7, 2));

        for (var number = 1; number <= 1000; number++)
        {
            flow.Clock.SetSeconds(number * 59L / 1000);
            flow.Receive(RpcEvents.CallLine(rulesetHash: number.ToString("x16", CultureInfo.InvariantCulture)));
        }

        Assert.Equal(1000, flow.Queue.Count);
        Assert.Equal([WarningFor("0000000000000001")], flow.Log.Warnings);
        Assert.InRange(flow.HashWatch.RememberedHashCount, 0, 1);
    }
}
