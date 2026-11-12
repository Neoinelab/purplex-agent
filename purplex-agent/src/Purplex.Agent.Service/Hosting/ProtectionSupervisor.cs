using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Hosting;

/// <summary>
/// 안전 잠금이 허락한 보호의 시작 경로를 함께 띄우고 함께 멈춘다(RPC-004 BR-11, BR-22). 허락하지 않은 보호는 없다(null).
/// 두 경로는 서로 기다리지 않고, 멈출 때 두 기다림은 동시에 진행한다. 공용 consumer는 두 경로가 모두 마친 뒤 마지막에 멈춘다.
/// </summary>
public sealed class ProtectionSupervisor
{
    private readonly LdapProtectionHost? _ldap;
    private readonly RpcProtectionHost? _rpc;
    private readonly ISharedConsumer? _consumer;

    public ProtectionSupervisor(LdapProtectionHost? ldap = null, RpcProtectionHost? rpc = null, ISharedConsumer? consumer = null)
    {
        _ldap = ldap;
        _rpc = rpc;
        _consumer = consumer;
    }

    public void Start()
    {
        _ldap?.Start();
        _rpc?.Start();
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        var stops = new List<Task>(2);
        if (_ldap is not null)
        {
            stops.Add(_ldap.StopAsync(cancellationToken));
        }

        if (_rpc is not null)
        {
            stops.Add(_rpc.StopAsync(cancellationToken));
        }

        await Task.WhenAll(stops).ConfigureAwait(false);
        if (_consumer is not null)
        {
            await _consumer.StopAsync().ConfigureAwait(false);
        }
    }
}
