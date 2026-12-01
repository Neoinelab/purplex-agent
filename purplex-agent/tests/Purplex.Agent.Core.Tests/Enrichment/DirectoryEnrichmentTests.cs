using System.DirectoryServices.Protocols;
using Purplex.Agent.Core.Enrichment;
using Purplex.Agent.Core.Tests.Collector;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Enrichment;

/// <summary>AD 보강 대상과 값, 없거나 실패할 때(PIPE-001 BR-48~BR-53).</summary>
public sealed class DirectoryEnrichmentTests
{
    private const string Sales = "OU=Sales,DC=corp,DC=example";

    private static void AdvanceWhenDue(StageRig rig, int ms)
    {
        Assert.True(SpinWait.SpinUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(ms)), TimeSpan.FromSeconds(10)), $"{ms}ms 타이머가 없습니다");
        rig.Clock.Advance(TimeSpan.FromMilliseconds(ms));
    }

    // Scenario: PIPE-001/S-46 작업마다 정해진 값만 조회해 붙인다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-46")]
    [InlineData("delete", "Blocked", 3, true)]
    [InlineData("delete", "Allowed", 3, true)]
    [InlineData("modify", "Allowed", null, false)]
    [InlineData("add", "Blocked", null, false)]
    [InlineData("modifydn", "Allowed", null, false)]
    public void Process_ChangingOperation_AttachesTypeAndChildrenForDeleteOnly(string operation, string action, int? children, bool countChildren)
    {
        var lookup = new FakeDirectoryLookup();
        var rig = new StageRig(new StageRigParts { Lookup = lookup });

        rig.Receive(operation, Sales, action);

        Assert.Equal(new DirectoryDetails("organizationalUnit", children), Assert.Single(rig.Queue.Snapshot()).Directory);
        Assert.Equal([new DirectoryQuery(Sales, countChildren)], lookup.Queries);
    }

    // Scenario: PIPE-001/S-46 작업마다 정해진 값만 조회해 붙인다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-46")]
    [InlineData("search")]
    [InlineData("compare")]
    [InlineData("extended")]
    [InlineData("config_updated")]
    public void Process_ReadOrManagementOperation_LooksNothingUp(string operation)
    {
        var lookup = new FakeDirectoryLookup();
        var rig = new StageRig(new StageRigParts { Lookup = lookup });

        rig.Receive(operation == "config_updated" ? LdapEvents.ManagementLine("config_updated") : StageRig.Line(operation, Sales));

        Assert.Null(Assert.Single(rig.Queue.Snapshot()).Directory);
        Assert.Empty(lookup.Queries);
    }

    // Scenario: PIPE-001/S-46 작업마다 정해진 값만 조회해 붙인다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-46")]
    public void Enrich_RpcBlockedCall_ReturnsSameEventWithoutLookup()
    {
        var lookup = new FakeDirectoryLookup();
        var enricher = new DirectoryEnricher(lookup, new EnricherReporting(new ListAgentLog(), new ManualTimeProvider()));
        var rpc = CollectorSamples.Rpc("call-blocked-tcp");

        var result = enricher.Enrich(rpc);

        Assert.Same(rpc, result);
        Assert.Empty(lookup.Queries);
    }

    // Scenario: PIPE-001/S-47 조회하지 않거나 객체가 없으면 보강 없이 통과하고 쉬지 않는다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-47")]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    public void Process_EmptyDnOrMissingObject_PassesWithoutRest(bool missingObject, int queries)
    {
        var lookup = new FakeDirectoryLookup { Answer = _ => DirectoryAnswer.Missing };
        var rig = new StageRig(new StageRigParts { Lookup = lookup });

        rig.Receive("delete", missingObject ? "CN=Gone1,DC=corp,DC=example" : string.Empty);
        rig.Clock.Advance(TimeSpan.FromMilliseconds(10));
        rig.Receive("delete", missingObject ? "CN=Gone2,DC=corp,DC=example" : string.Empty);

        Assert.All(rig.Queue.Snapshot(), item => Assert.Null(item.Directory));
        Assert.Equal(2, rig.Queue.Count);
        Assert.Equal(queries, lookup.Queries.Count);
        Assert.DoesNotContain(rig.Log.Warnings, line => line.StartsWith("AD 정보를 조회하지 못해", StringComparison.Ordinal));
    }

    // Scenario: PIPE-001/S-48 조회가 실패하면 통과시키고 30초 동안 조회하지 않는다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-48")]
    [InlineData("hang", "시간 초과 (1000ms)")]
    [InlineData("ldap", "LDAP insufficientAccessRights")]
    [InlineData("invalid", "InvalidOperationException")]
    public async Task Process_LookupFails_PassesThenRestsThirtySeconds(string failure, string cause)
    {
        var lookup = new FakeDirectoryLookup
        {
            Hang = index => index == 0 && failure == "hang",
            Failure = index => index != 0 ? null : failure switch
            {
                "ldap" => new DirectoryLookupException("insufficientAccessRights"),
                "invalid" => new InvalidOperationException("가짜"),
                _ => null,
            },
            Answer = _ => new DirectoryAnswer(true, ["top", "person", "organizationalPerson", "user"], 0),
        };
        var rig = new StageRig(new StageRigParts { Lookup = lookup });
        var start = rig.Clock.GetUtcNow();

        var first = Task.Run(() => rig.Receive("modify", "CN=A,DC=corp,DC=example"));
        if (failure == "hang")
        {
            AdvanceWhenDue(rig, 1000);
        }

        await first.WaitAsync(TimeSpan.FromSeconds(10));
        rig.Clock.SetUtcNow(start.AddMilliseconds(10_000));
        rig.Receive("modify", "CN=B,DC=corp,DC=example");
        var queriesDuringRest = lookup.Queries.Count;
        rig.Clock.SetUtcNow(start.AddMilliseconds(30_000));
        rig.Receive("modify", "CN=C,DC=corp,DC=example");

        var items = rig.Queue.Snapshot();
        Assert.Equal([null, null, new DirectoryDetails("user", null)], items.Select(item => item.Directory));
        Assert.Equal(1, queriesDuringRest);
        Assert.Equal(2, lookup.Queries.Count);
        Assert.Equal([$"AD 정보를 조회하지 못해 30초 동안 보강을 건너뜁니다: {cause}"], rig.Log.Warnings.Where(line => line.StartsWith("AD 정보를", StringComparison.Ordinal)));
        Assert.Contains("AD 정보 조회가 다시 됩니다", rig.Log.Infos);
    }

    // DirectoryOperationException(timeLimitExceeded)는 Infrastructure(LdapDirectoryLookup)가 DirectoryLookupException("timeLimitExceeded")로 바꿔 Core에 넘긴다.
    // Scenario: PIPE-001/S-78 1000ms 상한이 지나 멈춘 조회는 어떤 예외로 끝나도 원인을 시간 초과로 적는다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-78")]
    [InlineData("canceled")]
    [InlineData("ldap")]
    [InlineData("time-limit")]
    public async Task Process_LookupStoppedAtLimit_CausesTimeoutWhateverItThrows(string thrown)
    {
        var lookup = new FakeDirectoryLookup
        {
            Hang = index => index == 0,
            CancelledFailure = thrown switch
            {
                "ldap" => new LdapException(81, "서버에 연결할 수 없음"),
                "time-limit" => new DirectoryLookupException("timeLimitExceeded"),
                _ => new OperationCanceledException(),
            },
        };
        var rig = new StageRig(new StageRigParts { Lookup = lookup });

        var first = Task.Run(() => rig.Receive("modify", "CN=A,DC=corp,DC=example"));
        AdvanceWhenDue(rig, 1000);
        await first.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Null(Assert.Single(rig.Queue.Snapshot()).Directory);
        Assert.Equal(["AD 정보를 조회하지 못해 30초 동안 보강을 건너뜁니다: 시간 초과 (1000ms)"], rig.Log.Warnings.Where(line => line.StartsWith("AD 정보를", StringComparison.Ordinal)));
    }
}
