using System.Diagnostics;
using System.Text;
using Purplex.Agent.Communication.SharedMemory;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Integration.Tests.Support;

namespace Purplex.Agent.Integration.Tests;

/// <summary>실제 Windows 공유 메모리와 변경 알림을 시험 이름으로 만들어 쓰기와 읽기를 확인한다. tools/run-integration-tests.ps1로 돌린다.</summary>
public sealed class SharedMemoryIntegrationTests
{
    private static readonly SharedRuleSlotSettings Slot = new(1, 65536);

    private static byte[] Doc(string name) => Encoding.UTF8.GetBytes($"{{\"doc\":\"{name}\"}}");

    // Scenario: LDAP-001/S-78 변경 알림을 켜면 1초 안에 새 문서가 보인다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-78")]
    public async Task Write_RaisesChangeSignal_ReaderSeesDocumentWithinOneSecondAndSignalAutoResets()
    {
        var fixture = new ChannelFixture();
        using var writer = SharedRuleWriter.Open(fixture.TestProfile(), Slot);
        using var signal = EventWaitHandle.OpenExisting(fixture.Names.ChangeSignalName);
        using var reader = new SharedMemoryReader(fixture.Names.MemoryName);
        var seen = Task.Run(() => signal.WaitOne(TimeSpan.FromSeconds(10)) ? reader.Read(0) : null);
        await Task.Delay(200);

        var result = writer.Write(Doc("A"));
        var outcome = await seen.WaitAsync(TimeSpan.FromSeconds(1));

        Assert.True(result.Succeeded);
        Assert.NotNull(outcome);
        Assert.Equal(SharedMemoryReader.Kind.Document, outcome.Kind);
        Assert.Equal(Doc("A"), outcome.Document);
        Assert.Equal(1UL, outcome.Sequence);
        Assert.False(signal.WaitOne(TimeSpan.FromMilliseconds(500)));
    }

    // Scenario: LDAP-001/S-79 알림을 놓쳐도 확인 주기 안에 새 문서가 보인다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-79")]
    public async Task Write_WithoutWaitingForSignal_PollingReaderSeesDocumentWithinTwoSeconds()
    {
        var fixture = new ChannelFixture();
        using var writer = SharedRuleWriter.Open(fixture.TestProfile(), Slot);
        using var reader = new SharedMemoryReader(fixture.Names.MemoryName);
        using var stop = new CancellationTokenSource();
        var seen = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                var outcome = reader.Read(0);
                if (outcome.Kind == SharedMemoryReader.Kind.Document)
                {
                    return outcome;
                }

                Thread.Sleep(1000);
            }

            return null;
        });
        await Task.Delay(100);

        writer.Write(Doc("A"));
        var outcome = await seen.WaitAsync(TimeSpan.FromSeconds(2));
        await stop.CancelAsync();

        Assert.NotNull(outcome);
        Assert.Equal(Doc("A"), outcome.Document);
    }

    // Scenario: LDAP-001/S-80 실제 매핑에서 쓰기와 읽기가 겹쳐도 찢어진 문서가 없다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-80")]
    public async Task Write_WhileAnotherHandleReads_NeverYieldsTornDocument()
    {
        var fixture = new ChannelFixture();
        var small = Encoding.UTF8.GetBytes("{\"doc\":\"" + new string('a', 100) + "\"}");
        var large = Encoding.UTF8.GetBytes("{\"doc\":\"" + new string('b', 60000) + "\"}");
        using var writer = SharedRuleWriter.Open(fixture.TestProfile(), Slot);
        writer.Write(small);
        using var reader = new SharedMemoryReader(fixture.Names.MemoryName);
        using var done = new CancellationTokenSource();
        var foreign = 0;
        var rejected = 0;
        var documents = 0;
        var readerTask = Task.Run(() =>
        {
            while (!done.IsCancellationRequested)
            {
                var outcome = reader.Read(0);
                if (outcome.Kind == SharedMemoryReader.Kind.Rejected)
                {
                    rejected++;
                }
                else if (outcome.Kind == SharedMemoryReader.Kind.Document)
                {
                    documents++;
                    foreign += outcome.Document.AsSpan().SequenceEqual(small) || outcome.Document.AsSpan().SequenceEqual(large) ? 0 : 1;
                }
            }
        });

        var deadline = Stopwatch.StartNew();
        for (var index = 0; deadline.Elapsed < TimeSpan.FromSeconds(5); index++)
        {
            Assert.True(writer.Write(index % 2 == 0 ? large : small).Succeeded);
        }

        await done.CancelAsync();
        await readerTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(documents > 0);
        Assert.Equal(0, foreign);
        Assert.Equal(0, rejected);
    }

    // Scenario: LDAP-001/S-81 쓰는 쪽이 다시 시작해도 객체와 일련번호가 유지된다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-81")]
    public void Open_AfterWriterRestart_ContinuesSequenceThroughTheSameObject()
    {
        var fixture = new ChannelFixture();
        using var reader = CreateReaderAfterFiveWrites(fixture);

        using (var restarted = SharedRuleWriter.Open(fixture.TestProfile(), Slot))
        {
            Assert.True(restarted.Write(Doc("B")).Succeeded);
        }

        var outcome = reader.Read(5);
        Assert.Equal(SharedMemoryReader.Kind.Document, outcome.Kind);
        Assert.Equal(6UL, outcome.Sequence);
        Assert.Equal(Doc("B"), outcome.Document);
    }

    private static SharedMemoryReader CreateReaderAfterFiveWrites(ChannelFixture fixture)
    {
        using var first = SharedRuleWriter.Open(fixture.TestProfile(), Slot);
        for (var index = 1; index <= 5; index++)
        {
            Assert.True(first.Write(Doc($"doc{index}")).Succeeded);
        }

        // 읽는 쪽 핸들은 쓰는 쪽을 닫은 뒤에도 객체를 붙잡고 있다.
        return new SharedMemoryReader(fixture.Names.MemoryName);
    }
}
