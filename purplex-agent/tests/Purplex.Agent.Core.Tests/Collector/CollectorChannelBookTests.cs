using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Collector;

/// <summary>채널 하나의 노드 쉬는 시간, 실패 로그, 연속 실패 수, 상태 사유(COLL-001 BR-46, BR-49, BR-54~BR-56).</summary>
public sealed class CollectorChannelBookTests
{
    private const string A = "http://10.0.80.11:3030";
    private const string B = "http://10.0.80.12:3030";
    private const string Timeout = "연결 시간 초과 (5000ms)";
    private const string Refused = "gRPC Unavailable: refused";

    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _log = new();

    private CollectorChannelBook Book(CollectorChannel channel = CollectorChannel.Ldap)
    {
        var book = new CollectorChannelBook(new CollectorChannelSetup(channel, InitialPauseSec: 1, MaxPauseSec: 60), _clock, _log);
        book.UseTargets([A]);
        return book;
    }

    private TimeSpan PauseOf(CollectorChannelBook book) => book.PausedUntil(A)!.Value - _clock.GetUtcNow();

    // Scenario: COLL-001/S-34 실패한 노드의 쉬는 시간은 두 배씩 늘고 성공하면 처음으로 돌아간다
    [Fact]
    [Trait("Scenario", "COLL-001/S-34")]
    public void Failed_RepeatedThenSucceeded_DoublesPauseUpToMaxAndResets()
    {
        var book = Book();
        var pauses = new List<double>();

        for (var attempt = 0; attempt < 8; attempt++)
        {
            book.Failed(A, Timeout);
            var pause = PauseOf(book);
            pauses.Add(pause.TotalMilliseconds);
            _clock.Advance(pause);
        }

        book.Succeeded(A);
        book.Failed(A, Timeout);

        Assert.Equal([1000, 2000, 4000, 8000, 16000, 32000, 60000, 60000], pauses);
        Assert.Contains($"Collector로 다시 보내기 시작했습니다: LDAP gRPC {A}", _log.Infos);
        Assert.Equal(TimeSpan.FromMilliseconds(1000), PauseOf(book));
    }

    // Scenario: COLL-001/S-36 같은 원인의 실패는 L403을 한 번만 남긴다
    [Fact]
    [Trait("Scenario", "COLL-001/S-36")]
    public void Failed_SameCauseRepeatedThenNewCause_WarnsOncePerCause()
    {
        var book = Book();

        foreach (var cause in new[] { Timeout, Timeout, Timeout, Refused, Refused })
        {
            book.Failed(A, cause);
        }

        var warnings = _log.Warnings.Where(line => line.StartsWith("Collector로 보내지 못했습니다: ", StringComparison.Ordinal)).ToList();
        Assert.Equal([$"Collector로 보내지 못했습니다: LDAP gRPC {A}: {Timeout}", $"Collector로 보내지 못했습니다: LDAP gRPC {A}: {Refused}"], warnings);
    }

    // Scenario: COLL-001/S-42 연속 실패 3번에서 사유를 켠다
    [Theory]
    [Trait("Scenario", "COLL-001/S-42")]
    [InlineData(2, null)]
    [InlineData(3, "Collector disconnected after 3 consecutive attempts: LDAP gRPC - 연결 시간 초과 (5000ms)")]
    [InlineData(5, "Collector disconnected after 3 consecutive attempts: LDAP gRPC - 연결 시간 초과 (5000ms)")]
    public void StatusReason_AfterConsecutiveFailures_TurnsOnAtThree(int failures, string? reason)
    {
        var book = Book();

        for (var attempt = 0; attempt < failures; attempt++)
        {
            book.Failed(A, Timeout);
        }

        Assert.Equal(reason, book.StatusReason);
    }

    // Scenario: COLL-001/S-43 원인이 바뀌면 사유 글자도 바뀌고 성공하면 꺼진다
    [Fact]
    [Trait("Scenario", "COLL-001/S-43")]
    public void StatusReason_NewCauseThenSuccess_FollowsCauseAndClears()
    {
        var book = Book(CollectorChannel.Rpc);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            book.Failed(A, Timeout);
        }

        book.Failed(A, Refused);
        var afterFailure = book.StatusReason;
        book.Succeeded(A);

        Assert.Equal("Collector disconnected after 3 consecutive attempts: RPC gRPC - gRPC Unavailable: refused", afterFailure);
        Assert.Null(book.StatusReason);
        Assert.Equal(0, book.ConsecutiveFailures);
    }

    // Scenario: COLL-001/S-42 연속 실패 3번에서 사유를 켠다
    [Theory]
    [Trait("Scenario", "COLL-001/S-42")]
    [InlineData(3, 0, false)]
    [InlineData(5, 2, false)]
    [InlineData(3, 3, true)]
    public void StatusReason_TwoNodes_TurnsOnOnlyWhenEveryNodeFailedThreeTimes(int failuresOfA, int failuresOfB, bool on)
    {
        var book = Book();
        book.UseTargets([A, B]);

        for (var attempt = 0; attempt < failuresOfA; attempt++)
        {
            book.Failed(A, Timeout);
        }

        for (var attempt = 0; attempt < failuresOfB; attempt++)
        {
            book.Failed(B, Timeout);
        }

        Assert.Equal(on, book.StatusReason is not null);
    }

    // Scenario: COLL-001/S-43 원인이 바뀌면 사유 글자도 바뀌고 성공하면 꺼진다
    [Fact]
    [Trait("Scenario", "COLL-001/S-43")]
    public void StatusReason_OneNodeSucceeds_ClearsAndKeepsOtherNodeCount()
    {
        var book = Book();
        book.UseTargets([A, B]);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            book.Failed(A, Timeout);
            book.Failed(B, Timeout);
        }

        book.Succeeded(B);
        var afterSuccess = book.StatusReason;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            book.Failed(B, Refused);
        }

        Assert.Null(afterSuccess);
        Assert.NotNull(book.StatusReason);
    }
}
