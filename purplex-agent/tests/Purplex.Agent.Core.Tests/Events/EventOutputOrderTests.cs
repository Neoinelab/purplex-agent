using System.Text;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>LDAP 일반 이벤트의 출력 순서(PIPE-001 BR-64).</summary>
public sealed class EventOutputOrderTests
{
    /// <summary>불린 순간에 메모리 큐에 든 수와 앞선 출력을 차례로 적는 받는 곳.</summary>
    private sealed class OrderLog
    {
        public List<string> Steps { get; } = [];

        public EventMemoryQueue? Queue { get; set; }

        public void Note(string step) => Steps.Add($"{step} (큐 {Queue?.Count ?? -1})");
    }

    private sealed class EventLogStep(OrderLog order) : IEventLogSink
    {
        public void OnLdapEvent(NormalizedEvent item) => order.Note("Windows 이벤트 로그 대기열");
    }

    private sealed class RecentStep(OrderLog order) : IRecentEventSink
    {
        public void Append(NormalizedEvent item) => order.Note("최근 이벤트 파일");
    }

    // Scenario: PIPE-001/S-56 LDAP 일반 이벤트는 큐, Windows 이벤트 로그, 최근 이벤트 파일 순서로 나간다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-56")]
    public void Process_BlockedSearch_QueueThenEventLogThenRecentFile()
    {
        var order = new OrderLog();
        var rig = new StageRig(new StageRigParts { EventLog = new EventLogStep(order), Recent = new RecentStep(order) });
        order.Queue = rig.Queue;

        rig.Receive(Encoding.UTF8.GetBytes(ContractSamples.ReadText("ldap-event/search-blocked.jsonl")));

        Assert.Equal(["Windows 이벤트 로그 대기열 (큐 1)", "최근 이벤트 파일 (큐 1)"], order.Steps);
    }
}
