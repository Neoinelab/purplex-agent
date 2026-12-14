using System.Globalization;
using System.Runtime.CompilerServices;
using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Collector;

/// <summary>
/// 정규화된 이벤트를 보낼 값으로 바꾼다(COLL-001 BR-17~BR-31, 4.4절). 무작위인 message_id 말고는 입력만 보고 같은 결과를 낸다.
/// message_id는 처리 단계가 큐에 넣을 때 붙인 값을 그대로 쓴다(PIPE-001 BR-2). 붙지 않은 이벤트(시험 등)만 인스턴스마다 한 번 정한다.
/// </summary>
public sealed class CollectorMessageBuilder
{
    private const int MessageId = 1;
    private const int AgentId = 2;
    private const int AgentIp = 3;
    private const int Timestamp = 4;
    private const int EventType = 5;

    private readonly ConditionalWeakTable<NormalizedEvent, string> _ids = [];
    private readonly string _agentIp;

    public CollectorMessageBuilder(string agentIp)
    {
        _agentIp = agentIp;
    }

    public CollectorMessage Build(NormalizedEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var draft = new CollectorMessageDraft();
        if (item.Origin == EventOrigin.Rpc && item.RpcSource is { } rpc)
        {
            AddMeta(draft, item, CollectorChannel.Rpc);
            RpcMessageFields.Add(draft, rpc, item.Verdict);
            return new CollectorMessage(CollectorChannel.Rpc, CollectorEventTypes.Of(CollectorChannel.Rpc, item.Source.Operation), draft);
        }

        AddMeta(draft, item, CollectorChannel.Ldap);
        LdapMessageFields.Add(draft, item);
        return new CollectorMessage(CollectorChannel.Ldap, CollectorEventTypes.Of(CollectorChannel.Ldap, item.Source.Operation), draft);
    }

    private void AddMeta(CollectorMessageDraft draft, NormalizedEvent item, CollectorChannel channel)
    {
        draft.Texts[MessageId] = item.MessageId.Length > 0
            ? item.MessageId
            : _ids.GetValue(item, static _ => Guid.NewGuid().ToString("D", CultureInfo.InvariantCulture));
        draft.Texts[AgentId] = item.AgentId;
        draft.Texts[AgentIp] = _agentIp;
        draft.Times[Timestamp] = CollectorTimestamp.FromMilliseconds(item.Source.Timestamp);
        draft.Texts[EventType] = CollectorEventTypes.Of(channel, item.Source.Operation);
    }
}
