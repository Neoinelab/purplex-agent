using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Infrastructure.Events;

namespace Purplex.Agent.Core.Tests.Events;

public sealed class EventTailFileTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _log = new();

    public void Dispose() => _folder.Dispose();

    private sealed class NoReports : IApplyReportHandler
    {
        public ApplyOutcome HandleReport(LdapEventEntry entry) => new(ApplyResult.None);
    }

    private sealed class NoStatus : IRuntimeStatusSource
    {
        public StatusAttachment Current() => new(0, 0, 0, 0);
    }

    private static string[] Lines(string path) => File.ReadAllLines(path).Where(line => line.Length > 0).ToArray();

    // Scenario: LDAP-001/S-70 최근 이벤트를 모아서 쓴다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-70")]
    [InlineData(49, false, false, 0)]
    [InlineData(50, false, false, 50)]
    [InlineData(1, true, false, 1)]
    [InlineData(1, false, true, 1)]
    public void Append_BatchesFiftyLinesOrOneSecondOrShutdown(int events, bool oneSecondPasses, bool shutDown, int lines)
    {
        var path = _folder.Write("recent-events.jsonl", string.Empty);
        var writer = new EventTailFile(path, _clock, _log);
        for (var index = 0; index < events; index++)
        {
            writer.Append(LdapEvents.Normalized($"dn{index}", index + 1));
        }

        if (oneSecondPasses)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            writer.FlushIfDue();
        }

        if (shutDown)
        {
            writer.Dispose();
        }

        Assert.Equal(lines, Lines(path).Length);
        if (lines > 0)
        {
            using var first = JsonDocument.Parse(Lines(path)[0]);
            Assert.Equal(
                ["timestamp", "operation", "sourceIp", "user", "action", "dn", "filter", "matchedRuleName"],
                first.RootElement.EnumerateObject().Select(property => property.Name));
        }
    }

    // Scenario: LDAP-001/S-71 최근 이벤트 파일은 회전하고 실패해도 흐름을 막지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-71")]
    public async Task Append_FileOverTwoThousandLines_KeepsNewestThousandAndTransportStillGetsAll()
    {
        var path = _folder.Write("recent-events.jsonl", string.Join('\n', Enumerable.Range(0, 2000).Select(index => $"{{\"timestamp\":{index}}}")) + "\n");
        var writer = new EventTailFile(path, _clock, _log);

        var transport = await Flow(writer, 50);

        var lines = Lines(path);
        Assert.Equal(1000, lines.Length);
        using var last = JsonDocument.Parse(lines[^1]);
        Assert.Equal("dn49", last.RootElement.GetProperty("dn").GetString());
        Assert.Equal(50, transport.Received.Count);
    }

    // Scenario: LDAP-001/S-71 최근 이벤트 파일은 회전하고 실패해도 흐름을 막지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-71")]
    public async Task Append_UnwritablePath_WarnsOnceAndTransportStillGetsAll()
    {
        var blocker = _folder.Write("blocker", "일반 파일");
        var writer = new EventTailFile(Path.Combine(blocker, "recent-events.jsonl"), _clock, _log);

        var transport = await Flow(writer, 50);

        Assert.Single(_log.Warnings);
        Assert.Equal(50, transport.Received.Count);
    }

    private async Task<FakeEventTransport> Flow(IRecentEventSink sink, int count)
    {
        var queue = new EventMemoryQueue(1000);
        var intake = new EventIntake(new LdapEventLineReader(_log), new ReceiveBuffer(1000), new ManagementBuffer(1024, _log));
        var stages = new EventStages
        {
            AgentId = "agent-1",
            Throttle = new EventThrottle(0, _clock),
            Reports = new NoReports(),
            HashWatch = new RulesetHashWatch(_clock, _log),
            Status = new NoStatus(),
            RecentEvents = sink,
        };
        var producer = new EventProducer(intake, stages, queue);
        for (var index = 0; index < count; index++)
        {
            producer.Accept(LdapEvents.SearchLine($"dn{index}", id: index + 1));
        }

        producer.ProcessAvailable();
        var transport = new FakeEventTransport();
        using var stop = new CancellationTokenSource();
        var run = new EventConsumer(queue, transport, new EventConsumerReporting(_log, TimeProvider.System)).RunAsync(stop.Token);
        Assert.True(SpinWait.SpinUntil(() => transport.Received.Count >= count, TimeSpan.FromSeconds(10)));
        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        return transport;
    }
}
