using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Grpc;

namespace Purplex.Agent.Communication.Collector;

/// <summary>보낼 값(Core)을 생성된 protobuf 메시지의 같은 번호 필드에 옮긴다. 다른 계산은 하지 않는다(COLL-001 BR-17).</summary>
public static class CollectorMessageWire
{
    public static IMessage ToWire(CollectorMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return message.Channel == CollectorChannel.Ldap ? ToLdap(message) : ToRpc(message);
    }

    private static LdapEvent ToLdap(CollectorMessage message)
    {
        var wire = new LdapEvent
        {
            MessageId = message.Text(LdapEvent.MessageIdFieldNumber),
            AgentId = message.Text(LdapEvent.AgentIdFieldNumber),
            AgentIp = message.Text(LdapEvent.AgentIpFieldNumber),
            Timestamp = TimeOf(message, LdapEvent.TimestampFieldNumber),
            EventType = message.Text(LdapEvent.EventTypeFieldNumber),
            Operation = message.Text(LdapEvent.OperationFieldNumber),
            SourceIp = message.Text(LdapEvent.SourceIpFieldNumber),
            SourcePort = message.Text(LdapEvent.SourcePortFieldNumber),
            User = message.Text(LdapEvent.UserFieldNumber),
            Dn = message.Text(LdapEvent.DnFieldNumber),
            Filter = message.Text(LdapEvent.FilterFieldNumber),
            Scope = message.Text(LdapEvent.ScopeFieldNumber),
            Oid = message.Text(LdapEvent.OidFieldNumber),
            Action = message.Text(LdapEvent.ActionFieldNumber),
            NewDn = message.Text(LdapEvent.NewDnFieldNumber),
            RequestValueSize = message.Number(LdapEvent.RequestValueSizeFieldNumber),
            MatchedRuleName = message.Text(LdapEvent.MatchedRuleNameFieldNumber),
        };
        wire.Attributes.AddRange(message.List(LdapEvent.AttributesFieldNumber));
        return wire;
    }

    private static RpcEvent ToRpc(CollectorMessage message) => new()
    {
        MessageId = message.Text(RpcEvent.MessageIdFieldNumber),
        AgentId = message.Text(RpcEvent.AgentIdFieldNumber),
        AgentIp = message.Text(RpcEvent.AgentIpFieldNumber),
        Timestamp = TimeOf(message, RpcEvent.TimestampFieldNumber),
        EventType = message.Text(RpcEvent.EventTypeFieldNumber),
        Protocol = message.Text(RpcEvent.ProtocolFieldNumber),
        Endpoint = message.Text(RpcEvent.EndpointFieldNumber),
        SourceAddress = message.Text(RpcEvent.SourceAddressFieldNumber),
        SrcPort = message.Text(RpcEvent.SrcPortFieldNumber),
        DestAddress = message.Text(RpcEvent.DestAddressFieldNumber),
        RpcServiceUuid = message.Text(RpcEvent.RpcServiceUuidFieldNumber),
        OperationNum = message.Number(RpcEvent.OperationNumFieldNumber),
        ClientName = message.Text(RpcEvent.ClientNameFieldNumber),
        AuthnLevel = message.Text(RpcEvent.AuthnLevelFieldNumber),
        AuthnSvc = message.Text(RpcEvent.AuthnSvcFieldNumber),
        ClientSid = message.Text(RpcEvent.ClientSidFieldNumber),
        FunctionName = message.Text(RpcEvent.FunctionNameFieldNumber),
        Action = message.Text(RpcEvent.ActionFieldNumber),
        Level = message.Text(RpcEvent.LevelFieldNumber),
        MatchedRuleName = message.Text(RpcEvent.MatchedRuleNameFieldNumber),
    };

    // 시각이 없으면 필드를 비워 둔다(BR-18의 "시각 없음").
    private static Timestamp? TimeOf(CollectorMessage message, int number) =>
        message.Time(number) is { } time ? new Timestamp { Seconds = time.Seconds, Nanos = time.Nanos } : null;
}
