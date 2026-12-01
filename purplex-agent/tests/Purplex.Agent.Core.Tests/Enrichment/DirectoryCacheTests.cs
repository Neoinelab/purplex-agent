using Purplex.Agent.Core.Enrichment;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Enrichment;

/// <summary>조회 결과 기억과 하위 개수 상한(PIPE-001 BR-50·BR-54).</summary>
public sealed class DirectoryCacheTests
{
    private static NormalizedEvent Event(string operation, string dn) =>
        EventNormalizer.Normalize(new LdapEventEntry { Operation = operation, Dn = dn, Action = "Allowed", Timestamp = 1700000000000 }, "DC01");

    // Scenario: PIPE-001/S-49 조회 결과는 DN마다 60초 동안 10000개까지 기억한다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-49")]
    public void Enrich_SameDnWithinMinute_UsesRememberedAnswer()
    {
        var lookup = new FakeDirectoryLookup { Answer = _ => new DirectoryAnswer(true, ["top", "user"], 0) };
        var rig = new StageRig(new StageRigParts { Lookup = lookup });
        var start = rig.Clock.GetUtcNow();

        rig.Receive(rig.NextLine("modify", "CN=A,DC=corp,DC=example"));
        rig.Clock.SetUtcNow(start.AddMilliseconds(30_000));
        rig.Receive(rig.NextLine("modify", "cn=a,dc=corp,dc=example"));
        rig.Clock.SetUtcNow(start.AddMilliseconds(60_000));
        rig.Receive(rig.NextLine("modify", "CN=A,DC=corp,DC=example"));

        Assert.Equal(2, lookup.Queries.Count);
        Assert.All(rig.Queue.Snapshot(), item => Assert.Equal(new DirectoryDetails("user", null), item.Directory));
    }

    // Scenario: PIPE-001/S-49 조회 결과는 DN마다 60초 동안 10000개까지 기억한다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-49")]
    public void Enrich_MoreThanTenThousandDns_ForgetsOldestFirst()
    {
        var lookup = new FakeDirectoryLookup { Answer = _ => new DirectoryAnswer(true, ["top", "user"], 0) };
        var enricher = new DirectoryEnricher(lookup, new EnricherReporting(new ListAgentLog(), new ManualTimeProvider()));

        for (var index = 0; index <= 10_000; index++)
        {
            enricher.Enrich(Event("modify", $"CN=U{index},DC=corp,DC=example"));
        }

        var before = lookup.Queries.Count;
        enricher.Enrich(Event("modify", "CN=U0,DC=corp,DC=example"));

        Assert.Equal(10_001, before);
        Assert.Equal(10_002, lookup.Queries.Count);
    }

    // Scenario: PIPE-001/S-50 하위 개수는 1000까지 센다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-50")]
    [InlineData(0, 0)]
    [InlineData(999, 999)]
    [InlineData(1000, 1000)]
    [InlineData(5000, 1000)]
    public void Process_DeleteWithChildren_CapsChildCountAtThousand(int actual, int expected)
    {
        var lookup = new FakeDirectoryLookup { Answer = _ => new DirectoryAnswer(true, ["top", "organizationalUnit"], actual) };
        var rig = new StageRig(new StageRigParts { Lookup = lookup });

        rig.Receive("delete", "OU=Sales,DC=corp,DC=example");

        Assert.Equal(expected, Assert.Single(rig.Queue.Snapshot()).Directory?.ChildCount);
    }
}
