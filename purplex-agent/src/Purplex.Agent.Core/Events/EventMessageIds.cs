using System.Globalization;

namespace Purplex.Agent.Core.Events;

/// <summary>메모리 큐에 넣는 순간 message_id를 붙인다(PIPE-001 BR-1). 전송 창구가 정하면 agent_ip가 바뀌어 다시 만들 때 값이 달라질 수 있다.</summary>
internal static class EventMessageIds
{
    public static NormalizedEvent Assign(NormalizedEvent item) =>
        item with { MessageId = Guid.NewGuid().ToString("D", CultureInfo.InvariantCulture) };
}
