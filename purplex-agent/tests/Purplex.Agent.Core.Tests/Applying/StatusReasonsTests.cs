using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>WAL 사유의 자리(PIPE-001 BR-38).</summary>
public sealed class StatusReasonsTests
{
    // Scenario: PIPE-001/S-37 WAL 사유는 포털 연결 사유 다음, RPC 주입 상태 사유 앞에 붙는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-37")]
    public void Current_FourReasonsSetInMixedOrder_PutsWalBetweenPortalAndRpcInjection()
    {
        var reasons = new StatusReasons(new ListAgentLog());
        const string injection = "RPC injection status unknown: 조사 실패";
        const string wal = "agent-fail: unconsumed WAL records 10001 exceed 10000";
        const string portal = "Collector disconnected: WebSocket";
        const string ldap = "Collector disconnected after 3 consecutive attempts: LDAP gRPC - 연결 시간 초과 (5000ms)";

        reasons.Set(StatusReasonSlot.RpcInjectionStatusUnknown, injection);
        reasons.Set(StatusReasonSlot.WalBacklog, wal);
        reasons.Set(StatusReasonSlot.PortalConnection, portal);
        reasons.Set(StatusReasonSlot.LdapCollector, ldap);

        Assert.Equal([ldap, portal, wal, injection], reasons.Current);
    }
}
