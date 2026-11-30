using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Collector;

/// <summary>RPC 메시지의 11~32 필드를 채운다(COLL-001 4.4절). 프로세스·포트·사용자 등 자리가 없는 값은 보내지 않는다(BR-31).</summary>
internal static class RpcMessageFields
{
    private const int Protocol = 11;
    private const int Endpoint = 12;
    private const int SourceAddress = 13;
    private const int SrcPort = 14;
    private const int DestAddress = 15;
    private const int ServiceUuid = 17;
    private const int OperationNumber = 18;
    private const int ClientName = 19;
    private const int AuthnLevel = 20;
    private const int AuthnSvc = 21;
    private const int ClientSid = 22;
    private const int FunctionName = 23;
    private const int Action = 30;
    private const int Level = 31;
    private const int MatchedRuleName = 32;

    public static void Add(CollectorMessageDraft draft, RpcEventEntry entry, string verdict)
    {
        draft.Texts[Protocol] = entry.Protocol;
        draft.Texts[Endpoint] = entry.Endpoint;
        draft.Texts[SourceAddress] = CollectorAddressForm.Unify(entry.SourceAddress);
        draft.Texts[SrcPort] = entry.SrcPort;
        draft.Texts[DestAddress] = CollectorAddressForm.Unify(entry.DestAddress);
        draft.Texts[ServiceUuid] = entry.UuidString;
        draft.Numbers[OperationNumber] = entry.OpNum;
        draft.Texts[ClientName] = entry.ClientName;
        draft.Texts[AuthnLevel] = RpcAuthenticationNames.Level(entry.AuthnLevel);
        draft.Texts[AuthnSvc] = RpcAuthenticationNames.Service(entry.AuthnSvc);
        draft.Texts[ClientSid] = entry.ClientSid;
        draft.Texts[FunctionName] = entry.FunctionName;
        draft.Texts[Action] = verdict;
        draft.Texts[Level] = verdict == "block" ? "Warning" : "Information";
        draft.Texts[MatchedRuleName] = entry.MatchedRuleName;
    }
}
