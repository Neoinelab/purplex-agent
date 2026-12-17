using System.Text;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Rules;

public sealed class UserSidUpdatesTests
{
    private const string Failure = "rules[2].except.users[0]: 사용자 이름을 SID로 바꾸지 못했습니다 (CORP\\alice)";
    private static readonly RuleFileContent File = new(Encoding.UTF8.GetBytes("{}"), DateTimeOffset.UnixEpoch);

    // Scenario: LDAP-009/S-05 사용자 변환 실패 후 조회는 실패 사유를 반환한다
    [Fact]
    [Trait("Scenario", "LDAP-009/S-05")]
    public void Pulled_UserSidFailed_OverridesAppliedHistoryWithSpecificReason()
    {
        var input = new RulePullInput(File.Bytes, File.Modified, null, true) { UserSidFailure = Failure };

        var response = RuleResponses.Pulled(input);

        Assert.False(response.Pull!.RuleUpdated);
        Assert.Equal("error: " + Failure, response.Pull.Message);
        Assert.Empty(response.Pull.NotInjected);
    }

    // Scenario: LDAP-009/S-06 조회 복구만으로 적용 성공을 보고하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-009/S-06")]
    public void RetryCompleted_SameHashWasAppliedBefore_KeepsFailureUntilNewDocumentIsConfirmed()
    {
        var clock = new ManualTimeProvider();
        var updates = new UserSidUpdates(clock, TimeSpan.FromSeconds(600));
        updates.Complete(updates.Begin(), File, HookDocumentOutcome.Failure([Failure]) with { UserSidFailure = true });
        var old = new HookDocument(ReadOnlyMemory<byte>.Empty, "same", "same", 1);
        var next = new HookDocument(ReadOnlyMemory<byte>.Empty, "same", "same", 1);
        clock.Advance(TimeSpan.FromSeconds(30));
        var retry = updates.Due()!;
        HookDocument? published = null;

        updates.RetryCompleted(retry, new HookDocumentOutcome(next, []), document =>
        {
            published = document;
            return new RulePublishOutcome(true, []);
        });

        Assert.Same(next, published);
        Assert.Equal(Failure, updates.FailureFor(old));
        Assert.Null(updates.FailureFor(next));
        Assert.Null(updates.Due());
    }

    // Scenario: LDAP-009/S-06 조회 복구만으로 적용 성공을 보고하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-009/S-06")]
    public void RetryCompleted_NewerDocumentArrived_DoesNotPublishStaleDocument()
    {
        var clock = new ManualTimeProvider();
        var updates = new UserSidUpdates(clock, TimeSpan.FromSeconds(600));
        updates.Complete(updates.Begin(), File, HookDocumentOutcome.Failure([Failure]) with { UserSidFailure = true });
        clock.Advance(TimeSpan.FromSeconds(30));
        var retry = updates.Due()!;
        updates.Begin();
        var published = false;

        updates.RetryCompleted(retry, new HookDocumentOutcome(new HookDocument(ReadOnlyMemory<byte>.Empty, "a", "a", 1), []), _ =>
        {
            published = true;
            return new RulePublishOutcome(true, []);
        });

        Assert.False(published);
    }

    // Scenario: LDAP-009/S-06 조회 복구만으로 적용 성공을 보고하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-009/S-06")]
    public void RetryCompleted_PublishingFails_KeepsFailureAndSchedulesRetry()
    {
        var clock = new ManualTimeProvider();
        var updates = new UserSidUpdates(clock, TimeSpan.FromSeconds(600));
        updates.Complete(updates.Begin(), File, HookDocumentOutcome.Failure([Failure]) with { UserSidFailure = true });
        clock.Advance(TimeSpan.FromSeconds(30));
        var retry = updates.Due()!;
        var document = new HookDocument(ReadOnlyMemory<byte>.Empty, "a", "a", 1);

        updates.RetryCompleted(retry, new HookDocumentOutcome(document, []), _ => new RulePublishOutcome(false, ["저장 실패"]));

        Assert.Equal("저장 실패", updates.FailureFor(document));
        Assert.Null(updates.Due());
        clock.Advance(TimeSpan.FromSeconds(60));
        Assert.NotNull(updates.Due());
    }

    // Scenario: LDAP-009/S-06 조회 복구만으로 적용 성공을 보고하지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-009/S-06")]
    public void RetryCompleted_ConfirmationArrivesDuringPublish_ClearsFailure()
    {
        var clock = new ManualTimeProvider();
        var updates = new UserSidUpdates(clock, TimeSpan.FromSeconds(600));
        updates.Complete(updates.Begin(), File, HookDocumentOutcome.Failure([Failure]) with { UserSidFailure = true });
        clock.Advance(TimeSpan.FromSeconds(30));
        var retry = updates.Due()!;
        var document = new HookDocument(ReadOnlyMemory<byte>.Empty, "a", "a", 1);

        updates.RetryCompleted(retry, new HookDocumentOutcome(document, []), sent =>
        {
            Assert.Null(updates.FailureFor(sent));
            return new RulePublishOutcome(true, []);
        });

        Assert.Null(updates.FailureFor(null));
    }
}
