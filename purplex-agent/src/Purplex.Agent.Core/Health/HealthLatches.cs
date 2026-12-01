using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.Health;

/// <summary>
/// 지난 판정 뒤의 버퍼 가득 참과 WAL 쓰기 실패를 사유로 옮긴다(BR-12~BR-14). 누적 수를 지난 값과 견주어
/// 판정 사이에 생겼다 사라진 일도 정확히 한 번의 판정에 보이게 한다. 판정 하나가 하나씩 부르므로 잠금이 없다.
/// </summary>
internal sealed class HealthLatches
{
    private readonly HealthRoundInputs _inputs;
    private readonly StatusReasons _reasons;
    private readonly Dictionary<StatusReasonSlot, long> _seen = [];

    public HealthLatches(HealthRoundInputs inputs, StatusReasons reasons)
    {
        _inputs = inputs;
        _reasons = reasons;
    }

    public void Apply()
    {
        Full(_inputs.LdapBuffer, StatusReasonSlot.LdapQueueFull, HealthReasonTexts.LdapQueueFull);
        Full(_inputs.RpcBuffer, StatusReasonSlot.RpcQueueFull, HealthReasonTexts.RpcQueueFull);
        Failure(_inputs.LdapWal, StatusReasonSlot.LdapQueueFailure, "LDAP");
        Failure(_inputs.RpcWal, StatusReasonSlot.RpcQueueFailure, "RPC");
    }

    private void Full(IQueueFullSource? source, StatusReasonSlot slot, string text)
    {
        if (source is null)
        {
            return;
        }

        var count = source.FullCount;
        var on = source.QueueFull || count > Seen(slot);
        _seen[slot] = count;
        Set(slot, on ? text : null);
    }

    private void Failure(IQueueFailureSource? source, StatusReasonSlot slot, string channel)
    {
        if (source is null)
        {
            return;
        }

        var mark = source.ReadQueueFailures();
        var on = mark.Count > Seen(slot);
        _seen[slot] = mark.Count;
        Set(slot, on ? HealthReasonTexts.QueueFailure(channel, mark.LastCause) : null);
    }

    private long Seen(StatusReasonSlot slot) => _seen.GetValueOrDefault(slot);

    private void Set(StatusReasonSlot slot, string? text)
    {
        if (text is null)
        {
            _reasons.Clear(slot);
        }
        else
        {
            _reasons.Set(slot, text);
        }
    }
}
