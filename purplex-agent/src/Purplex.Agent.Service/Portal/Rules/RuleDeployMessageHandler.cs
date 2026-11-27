using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>
/// ldap_config_push·rpc_config_push 처리(종류마다 하나). 받은 내용에서 document를 꺼내 D1을 남기고 배포 처리에 넘긴 뒤 바로 돌아와,
/// 배포가 DLL 보고를 기다리는 동안에도 다음 메시지(health, 조회)에 답하게 한다(PORTAL-002 BR-1·BR-2·BR-22).
/// </summary>
public sealed class RuleDeployMessageHandler : IPortalHandler
{
    private readonly RuleDeployKind _kind;
    private readonly RuleDeployService _service;
    private readonly PortalReplies _replies;

    public RuleDeployMessageHandler(RuleDeployKind kind, RuleDeployService service, PortalReplies replies)
    {
        _kind = kind;
        _service = service;
        _replies = replies;
    }

    public async Task<string?> HandleAsync(string content, CancellationToken cancellationToken)
    {
        var session = _replies.Current;
        if (session is null)
        {
            return null;
        }

        var read = RuleDeployReader.Read(new PortalMessage(MessageType, content));
        if (read.Document is null)
        {
            await _service.AnswerAsync(new RuleDeployRequest(_kind, [], session), RuleResponses.MissingDocument(), cancellationToken).ConfigureAwait(false);
            return null;
        }

        _replies.Log.Info(PortalRuleLogText.Received(_kind, read.Document.Length));
        // 배경에서 끝까지 처리한다. 서비스가 멈추면 같은 토큰으로 그만두고 응답하지 않는다.
        _ = _service.BeginAsync(new RuleDeployRequest(_kind, read.Document, session), cancellationToken);
        return null;
    }

    private string MessageType => _kind == RuleDeployKind.Ldap ? "ldap_config_push" : "rpc_config_push";
}
