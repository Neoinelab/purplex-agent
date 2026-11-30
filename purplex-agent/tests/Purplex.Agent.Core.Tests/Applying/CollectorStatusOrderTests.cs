using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>Collector 사유 두 개의 자리(COLL-001 BR-57).</summary>
public sealed class CollectorStatusOrderTests
{
    // Scenario: COLL-001/S-44 사유 순서
    [Fact]
    [Trait("Scenario", "COLL-001/S-44")]
    public void Current_FourReasonsSetInMixedOrder_JoinsFiltersLdapRpcThenPortal()
    {
        var reasons = new StatusReasons(new ListAgentLog());
        const string filters = "RPC platform filters partially applied: 1 of 2";
        const string ldap = "Collector disconnected after 3 consecutive attempts: LDAP gRPC - 연결 시간 초과 (5000ms)";
        const string rpc = "Collector disconnected after 3 consecutive attempts: RPC gRPC - 연결 시간 초과 (5000ms)";
        const string portal = "Collector disconnected: WebSocket";

        reasons.Set(StatusReasonSlot.PortalConnection, portal);
        reasons.Set(StatusReasonSlot.RpcCollector, rpc);
        reasons.Set(StatusReasonSlot.LdapCollector, ldap);
        reasons.Set(StatusReasonSlot.PlatformFilters, filters);

        Assert.Equal([filters, ldap, rpc, portal], reasons.Current);
    }
}
