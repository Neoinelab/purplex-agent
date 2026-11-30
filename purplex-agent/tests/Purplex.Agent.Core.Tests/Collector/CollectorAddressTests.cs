using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Portal.Collectors;

namespace Purplex.Agent.Core.Tests.Collector;

/// <summary>주소 글자 맞추기(BR-26), 노드 주소(BR-34), 전송 대상 고르기(BR-33), 메시지 크기 상한(BR-32).</summary>
public sealed class CollectorAddressTests
{
    // Scenario: COLL-001/S-13 주소를 IPv4 형식에 맞춘다
    [Theory]
    [Trait("Scenario", "COLL-001/S-13")]
    [InlineData("10.0.0.5", "10.0.0.5")]
    [InlineData("::ffff:10.0.0.5", "10.0.0.5")]
    [InlineData("::1", "127.0.0.1")]
    [InlineData("fe80::1%4", "fe80::1")]
    [InlineData("2001:DB8::1", "2001:db8::1")]
    [InlineData("", "")]
    [InlineData("not-an-ip", "not-an-ip")]
    public void Unify_AddressText_ReturnsSentText(string received, string sent)
    {
        var result = CollectorAddressForm.Unify(received);

        Assert.Equal(sent, result);
    }

    // Scenario: COLL-001/S-21 노드를 주소로 바꾼다
    [Theory]
    [Trait("Scenario", "COLL-001/S-21")]
    [InlineData("10.0.80.11", 3030, false, "http://10.0.80.11:3030")]
    [InlineData("10.0.80.11", 3030, true, "https://10.0.80.11:3030")]
    [InlineData("fd00::11", 3030, true, "https://[fd00::11]:3030")]
    [InlineData("Collector-A.corp.example", 3030, false, "http://collector-a.corp.example:3030")]
    public void Of_Node_BuildsAddressForTlsSetting(string ip, int port, bool tls, string address)
    {
        var node = new CollectorNode("n1", ip, port);

        var result = CollectorNodeAddress.Of(node, tls);

        Assert.Equal(address, result);
    }

    // Scenario: COLL-001/S-20 채널의 전송 대상을 정한다
    [Theory]
    [Trait("Scenario", "COLL-001/S-20")]
    [InlineData("10.0.80.11,10.0.80.12", "http://10.9.0.1:3030", "", "http://10.0.80.11:3030,http://10.0.80.12:3030", "http://10.0.80.11:3030,http://10.0.80.12:3030")]
    [InlineData("", "http://10.9.0.1:3030", "http://10.9.0.2:3030", "http://10.9.0.1:3030", "http://10.9.0.2:3030")]
    [InlineData("", "http://10.9.0.1:3030", "", "http://10.9.0.1:3030", "")]
    [InlineData("", "", "", "", "")]
    public void Choose_FoundListThenFallback_GivesTargetsPerChannel(string found, string ldapFallback, string rpcFallback, string ldapTargets, string rpcTargets)
    {
        IReadOnlyList<CollectorNode> nodes = [.. Split(found).Select((ip, index) => new CollectorNode($"c{index}", ip, 3030))];

        var ldap = CollectorTargetChoice.Choose(nodes, Split(ldapFallback), tls: false);
        var rpc = CollectorTargetChoice.Choose(nodes, Split(rpcFallback), tls: false);

        Assert.Equal(Split(ldapTargets), ldap);
        Assert.Equal(Split(rpcTargets), rpc);
    }

    // Scenario: COLL-001/S-19 4,194,304바이트를 넘는 메시지는 보내지 않는다
    [Theory]
    [Trait("Scenario", "COLL-001/S-19")]
    [InlineData(4194304L, null)]
    [InlineData(4194305L, "메시지가 상한 4194304바이트를 넘음 (4194305바이트)")]
    public void Violation_MessageSize_ReportsCauseOnlyAboveLimit(long size, string? cause)
    {
        var result = CollectorMessageLimit.Violation(size);

        Assert.Equal(cause, result);
    }

    private static string[] Split(string text) => text.Length == 0 ? [] : text.Split(',');
}
