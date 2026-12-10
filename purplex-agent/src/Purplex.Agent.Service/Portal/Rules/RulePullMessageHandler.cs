using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Rules;

namespace Purplex.Agent.Service.Portal.Rules;

/// <summary>ldap_config_pull·rpc_config_pull 처리(종류마다 하나). 디스크 파일로 답하고 D13 또는 D14를 남긴다(PORTAL-002 BR-31~BR-34).</summary>
public sealed class RulePullMessageHandler : IPortalHandler
{
    private readonly RulePullReader _reader;
    private readonly PortalReplies _replies;

    public RulePullMessageHandler(RulePullReader reader, PortalReplies replies)
    {
        _reader = reader;
        _replies = replies;
    }

    public async Task<string?> HandleAsync(string content, CancellationToken cancellationToken)
    {
        var session = _replies.Current;
        var messageType = _reader.Kind == RuleDeployKind.Ldap ? "ldap_config_pull" : "rpc_config_pull";
        var response = _reader.Read();
        if (response.Success)
        {
            _replies.Log.Debug(PortalRuleLogText.PullAnswered(messageType, response.Pull?.RuleUpdated ?? false));
        }
        else
        {
            _replies.Log.Warn(PortalRuleLogText.PullFailed(messageType, response.Message));
        }

        if (session is not null)
        {
            await _replies.SendAsync(session, new PortalReply(messageType, response.Payload), cancellationToken).ConfigureAwait(false);
        }

        return null;
    }
}
