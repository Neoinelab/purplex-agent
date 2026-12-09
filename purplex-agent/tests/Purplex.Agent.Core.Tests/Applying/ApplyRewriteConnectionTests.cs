using System.Globalization;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

/// <summary>
/// 다시 쓰기는 DLL이 연결된 동안만 세고, 새 문서가 갱신을 끝내고, 쓰기가 실패해도 갱신은 이어진다(PORTAL-004 BR-4·BR-6·BR-7·BR-9).
/// </summary>
public sealed class ApplyRewriteConnectionTests
{
    private const string WriteFailurePrefix = "후킹 설정 문서를 공유 메모리에 쓰지 못했습니다: ";

    // 단계 글자: C 연결, D 끊김, +N N초 지남. 되돌릴 문서가 없어 B를 쓴 것은 처음 쓰기와 다시 쓰기뿐이다.
    // Scenario: PORTAL-004/S-05 끊기면 멈추고 다시 연결되면 다시 쓰기를 처음부터 센다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-05")]
    [InlineData("+15 D +3600", 1, false)]
    [InlineData("+15 D C +29", 3, false)]
    [InlineData("+15 D C +40", 4, true)]
    public void CheckTimeout_DisconnectAndReconnect_CountsRewritesFromTheStart(string steps, int rewrites, bool decided)
    {
        var rig = new TrackerRig(firstSequence: 8);
        rig.Tracker.Publish(Documents.B, ApplyOrigin.OperatorEdit);
        var noResponse = false;

        foreach (var step in steps.Split(' '))
        {
            if (step is "C" or "D")
            {
                rig.Tracker.SetConnected(step == "C");
            }
            else
            {
                var seconds = int.Parse(step.TrimStart('+'), CultureInfo.InvariantCulture);
                noResponse |= rig.Run(seconds).Any(outcome => outcome.Result == ApplyResult.TimedOut);
            }
        }

        Assert.Equal(rewrites, rig.Effects.Writes.Count - 1);
        Assert.Equal(decided, noResponse);
    }

    // Scenario: PORTAL-004/S-06 새 문서를 쓰면 이전 갱신이 끝나고 새 갱신이 처음부터 센다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-06")]
    public void Publish_NewDocumentDuringRewrites_StartsOverAndDropsTheOldUpdate()
    {
        var rig = TrackerRig.WithPendingB();
        rig.Run(15);
        Assert.Equal(TrackerRig.Waiting, rig.Warning);
        rig.Tracker.Publish(Documents.C, ApplyOrigin.OperatorEdit);
        var writes = rig.Effects.Writes.Count;

        var decided = rig.Run(9);

        Assert.Equal(writes, rig.Effects.Writes.Count);
        Assert.Empty(decided);
        Assert.Null(rig.Warning);
        Assert.Equal(0, rig.Effects.RestoreCalls);
        Assert.Equal((Documents.C, 10UL), (rig.Tracker.Pending!.Document, rig.Tracker.Pending.Sequence));
    }

    // Scenario: PORTAL-004/S-46 다시 쓰기의 공유 메모리 쓰기가 실패해도 실패 사유 없이 갱신을 이어 간다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-46")]
    public void CheckTimeout_OneRewriteFails_KeepsTheUpdateAndCountsItAsOneOfThree()
    {
        var rig = TrackerRig.WithPendingB();
        rig.Effects.FailingCalls.Add(rig.Effects.Calls + 2);
        var before = rig.Effects.Writes.Count;
        var failureWarnings = new List<int>();
        var failureReasons = new List<string?>();

        for (var second = 1; second <= 40; second++)
        {
            rig.Run(1);
            failureWarnings.Add(rig.Log.Warnings.Count(line => line.StartsWith(WriteFailurePrefix, StringComparison.Ordinal)));
            failureReasons.Add(rig.Reason);
        }

        Assert.Equal(2, rig.Effects.Writes.Skip(before).Count(write => write.Document == Documents.B));
        Assert.Equal((0, 1, 1), (failureWarnings[18], failureWarnings[19], failureWarnings[39]));
        Assert.All(failureReasons, Assert.Null);
        Assert.Equal(TrackerRig.NoResponse, rig.Warning);
        Assert.Equal(3, rig.Tracker.Snapshot.LastFailure!.Attempts);
    }

    // Scenario: PORTAL-004/S-47 다시 쓰기가 있어도 적용 이력은 한 항목이고 배포 시각은 처음 쓰기 때다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-47")]
    public void HandleReport_TwoReportsOfOneUpdate_RecordsOneEntryAndKeepsFirstWriteTime()
    {
        var rig = new TrackerRig(firstSequence: 8);
        var firstWrite = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
        rig.Clock.SetUtcNow(firstWrite);
        rig.Tracker.Publish(Documents.B, ApplyOrigin.PortalDeploy);
        rig.Run(20);

        rig.Confirm(Documents.B, 9);
        rig.Confirm(Documents.B, 10);

        Assert.Equal(9UL, Assert.Single(rig.Effects.Recorded).Sequence);
        Assert.Equal(firstWrite, rig.Ledger.Read(EventOrigin.Ldap)!.WrittenAt);
    }
}
