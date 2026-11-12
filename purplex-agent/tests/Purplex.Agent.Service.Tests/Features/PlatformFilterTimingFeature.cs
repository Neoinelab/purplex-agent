using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 에이전트는 시작 때와 파일이 바뀔 때만 Windows 필터를 다시 맞춘다. 시간은 Fake 시계로 옮기고, 변경 알림은 Fake 감시가 전한다.
/// 계약: <c>PlatformFilterChangeProcessor.NotifyChanged()</c>는 처리 중에도 바로 돌아오고, <c>Poll()</c>은 마지막 알림에서 500ms가 지났을 때 한 번만 처리한다.
/// </summary>
public sealed class PlatformFilterTimingFeature : IDisposable
{
    private readonly PlatformFilterRig _rig = new();

    public void Dispose() => _rig.Dispose();

    // Scenario: RPC-005/S-19 같은 파일의 필터가 이미 있어도 서비스 시작 때 다시 적용한다
    [Fact]
    [Trait("Scenario", "RPC-005/S-19")]
    public async Task Start_SameFiltersAlreadyInstalled_ReplacesThemInOneTransaction()
    {
        // Given
        _rig.WithB3Installed().WriteBytes(PlatformFilterRig.B3Bytes());
        var oldKeys = _rig.Engine.OwnKeys;
        // When
        await _rig.StartAsync();
        // Then
        var transaction = Assert.Single(_rig.Engine.CommittedTransactions);
        Assert.Equal(oldKeys.OrderBy(key => key), transaction.RemovedKeys.OrderBy(key => key));
        Assert.Equal(6, transaction.AddedKeys.Count);
        Assert.Empty(transaction.AddedKeys.Intersect(oldKeys));
    }

    // Scenario: RPC-005/S-20 파일이 바뀌면 마지막 알림에서 500ms 뒤에 한 번만 다시 적용한다
    [Fact]
    [Trait("Scenario", "RPC-005/S-20")]
    public async Task Notices_ApplyOnceFiveHundredMsAfterTheLastNoticeNotTheFirst()
    {
        // Given
        _rig.WriteBytes(PlatformFilterRig.B3Bytes());
        await _rig.StartAsync();
        var committedAtStart = _rig.Engine.CommittedTransactions.Count;
        // When 알림이 0ms, 100ms, 400ms에 온다. 첫 알림 기준이면 800ms에 처리되고 마지막 알림 기준이면 900ms에 처리된다.
        _rig.Save(PlatformFilterFiles.EfsOnly);
        _rig.Advance(TimeSpan.FromMilliseconds(100));
        _rig.Watcher.Raise();
        _rig.Advance(TimeSpan.FromMilliseconds(300));
        _rig.Watcher.Raise();
        _rig.Advance(TimeSpan.FromMilliseconds(400));
        var committedAt800 = _rig.Engine.CommittedTransactions.Count;
        _rig.Advance(TimeSpan.FromMilliseconds(100));
        // Then
        Assert.Equal(committedAtStart, committedAt800);
        Assert.Equal(committedAtStart + 1, _rig.Engine.CommittedTransactions.Count);
        Assert.Equal(PlatformFilterFiles.EfsOnlyLine, Assert.Single(_rig.Engine.OwnLines, line => !line.StartsWith("audit ", StringComparison.Ordinal)));
    }

    // Scenario: RPC-005/S-21 마지막으로 처리에 성공한 바이트와 같은 파일은 건너뛴다
    [Fact]
    [Trait("Scenario", "RPC-005/S-21")]
    public async Task SameBytesSavedAgain_AreSkippedWithoutOpeningEngine()
    {
        // Given
        _rig.WriteBytes(PlatformFilterRig.B3Bytes());
        await _rig.StartAsync();
        var sessions = _rig.Engine.SessionsOpened;
        // When
        _rig.SaveB3();
        _rig.Settle();
        // Then
        Assert.Equal(sessions, _rig.Engine.SessionsOpened);
    }

    // Scenario: RPC-005/S-22 Windows 적용이 실패한 뒤 같은 내용을 다시 저장하면 다시 시도한다
    [Fact]
    [Trait("Scenario", "RPC-005/S-22")]
    public async Task AfterCommitFailure_SavingSameContentAgainRetriesAndClearsReason()
    {
        // Given
        _rig.WriteBytes(PlatformFilterRig.B3Bytes());
        await _rig.StartAsync();
        _rig.Engine.FailAt(PlatformFilterStep.Commit, 0x80320002);
        _rig.Save(PlatformFilterFiles.EfsOnly);
        _rig.Settle();
        Assert.NotNull(_rig.PlatformReason);
        var committedBefore = _rig.Engine.CommittedTransactions.Count;
        // When
        _rig.Save(PlatformFilterFiles.EfsOnly);
        _rig.Settle();
        // Then
        Assert.Equal(committedBefore + 1, _rig.Engine.CommittedTransactions.Count);
        Assert.Equal(PlatformFilterFiles.EfsOnlyLine, Assert.Single(_rig.Engine.OwnLines, line => !line.StartsWith("audit ", StringComparison.Ordinal)));
        Assert.Null(_rig.PlatformReason);
    }

    // Scenario: RPC-005/S-23 파일 없음으로 지운 뒤 같은 내용의 파일을 다시 두면 다시 적용한다
    [Fact]
    [Trait("Scenario", "RPC-005/S-23")]
    public async Task AfterFileRemoval_PuttingSameContentBackAppliesAgain()
    {
        // Given
        _rig.WriteBytes(PlatformFilterRig.B3Bytes());
        await _rig.StartAsync();
        _rig.Delete();
        _rig.Settle();
        Assert.Empty(_rig.Engine.OwnLines);
        // When
        _rig.SaveB3();
        _rig.Settle();
        // Then
        Assert.Equal(PlatformFilterRig.B3Lines, _rig.Engine.OwnLines);
    }

    // Scenario: RPC-005/S-24 시작 때 처리 중에 파일이 바뀌면 시작 처리가 끝난 뒤 하나씩 처리한다
    [Fact]
    [Trait("Scenario", "RPC-005/S-24")]
    public async Task ChangeDuringStartupProcessing_RunsAfterStartupTransactionEnds()
    {
        // Given 시작 때 처리가 커밋에서 멈춘 것을 확인한 뒤에 변경이 온다.
        _rig.WriteBytes(PlatformFilterRig.B3Bytes());
        _rig.Engine.HoldNextCommit();
        await _rig.BeginStartAsync();
        Assert.True(_rig.Engine.WaitUntilCommitHeld(TimeSpan.FromSeconds(10)));
        var noticed = new TaskCompletionSource();
        // 알림·시계·처리기 호출을 배경 작업에서 부른다. 어느 것이 시작 처리를 기다려도 시험이 멈추지 않는다.
        var change = Task.Run(() =>
        {
            _rig.Save(PlatformFilterFiles.EfsOnly);
            _rig.Clock.Advance(TimeSpan.FromMilliseconds(500));
            noticed.SetResult();
            _rig.Processor.Poll();
        });
        await noticed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        // When 변경 처리가 시작 처리를 앞지르지 못하는지 잠깐 지켜본 뒤 시작 처리의 커밋을 푼다.
        Assert.False(SpinWait.SpinUntil(() => _rig.Engine.OverlapDetected, TimeSpan.FromMilliseconds(500)));
        Assert.Single(_rig.Engine.Transactions);
        _rig.Engine.ReleaseCommit();
        await change.WaitAsync(TimeSpan.FromSeconds(30));
        await _rig.Service.StartupCompleted.WaitAsync(TimeSpan.FromSeconds(30));
        _rig.WaitUntilIdle();
        // Then
        Assert.False(_rig.Engine.OverlapDetected);
        var transactions = _rig.Engine.CommittedTransactions;
        Assert.Equal(2, transactions.Count);
        Assert.True(transactions[1].Began > transactions[0].Ended);
        Assert.Equal(PlatformFilterFiles.EfsOnlyLine, Assert.Single(_rig.Engine.OwnLines, line => !line.StartsWith("audit ", StringComparison.Ordinal)));
    }

    // Scenario: RPC-005/S-28 서비스가 멈출 때 우리 필터를 지우지 않는다
    [Fact]
    [Trait("Scenario", "RPC-005/S-28")]
    public async Task Stop_DoesNotOpenEngineAndKeepsFilters()
    {
        // Given
        _rig.WriteBytes(PlatformFilterRig.B3Bytes());
        await _rig.StartAsync();
        var sessions = _rig.Engine.SessionsOpened;
        // When
        await _rig.StopAsync();
        // Then
        Assert.Equal(sessions, _rig.Engine.SessionsOpened);
        Assert.Equal(PlatformFilterRig.B3Lines, _rig.Engine.OwnLines);
    }
}
