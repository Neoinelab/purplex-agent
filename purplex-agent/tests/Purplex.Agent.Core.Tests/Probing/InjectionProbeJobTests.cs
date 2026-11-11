using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Probing;

/// <summary>조사 작업의 순서·주기(RPC-002 3.3절). Core 타입만 조립하고 Fake 시계와 Fake 정보 포트를 쓴다.</summary>
public sealed class InjectionProbeJobTests : IAsyncDisposable
{
    private readonly ProbeRig _rig = new();

    public ValueTask DisposeAsync() => _rig.DisposeAsync();

    // Scenario: RPC-002/S-14 조사가 주기보다 길어도 겹치지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-14")]
    public void Job_ScanLongerThanInterval_NextScanStartsOneIntervalAfterTheEnd()
    {
        var origin = _rig.Clock.GetUtcNow();
        _rig.Port.DuringList = () => _rig.Clock.Advance(TimeSpan.FromSeconds(90));
        _rig.Start(60);

        _rig.Driver.Tick(60);
        _rig.Driver.Tick(60);

        var offsets = _rig.Port.ListStartTimes.Select(time => (time - origin).TotalSeconds);
        Assert.Equal([60.0, 210.0], offsets);
        Assert.Equal(1, _rig.Port.MaxConcurrentLists);
    }

    // Scenario: RPC-002/S-15 조사가 끝나면 캐시를 통째로 바꾼다
    [Fact]
    [Trait("Scenario", "RPC-002/S-15")]
    public void Job_ScanEnds_CacheHoldsNewResultAndFinishTime()
    {
        _rig.Port.Add(1234, "spoolsv.exe", ProbeSamples.Missing());
        _rig.Port.Add(2210, "svchost.exe", ProbeSamples.Missing());
        _rig.Start(60);
        _rig.Driver.Tick(60);
        _rig.Port.Clear();
        _rig.Port.Add(1234, "spoolsv.exe", ProbeSamples.Injected());

        _rig.Driver.Tick(60);

        var latest = _rig.Recorder.Cache.Latest;
        Assert.NotNull(latest);
        Assert.Equal(0, latest.Result.CountOf(ProcessClass.Missing));
        Assert.Equal(1, latest.Result.CountOf(ProcessClass.Injected));
        Assert.Equal(_rig.Clock.GetUtcNow(), latest.CompletedAt);
    }

    // Scenario: RPC-002/S-17 조사 작업의 예외는 다음 주기를 막지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-17")]
    public void Job_ExceptionInFirstScan_NextIntervalScansAgain()
    {
        _rig.Port.FailNextListWith(new InvalidOperationException("첫 조사 실패"));
        _rig.Start(60);

        _rig.Driver.Tick(60);
        _rig.Driver.Tick(60);

        Assert.Equal(2, _rig.Port.CompletedLists);
        Assert.True(_rig.Recorder.Cache.Latest?.Result.Succeeded);
    }

    // Scenario: RPC-002/S-25 조사를 끄거나 첫 조사 전이면 두 사유가 모두 꺼져 있다
    [Theory]
    [Trait("Scenario", "RPC-002/S-25")]
    [InlineData(0, 120)]
    [InlineData(60, 59)]
    public void Job_DisabledOrBeforeFirstScan_BothReasonsAreOff(int intervalSec, int passedSeconds)
    {
        _rig.Port.Add(1234, "spoolsv.exe", ProbeSamples.Missing());
        _rig.Start(intervalSec, ProtectionMode.Both);

        _rig.Driver.Pass(passedSeconds);

        Assert.Null(_rig.Gap);
        Assert.Null(_rig.Unknown);
        Assert.Equal(0, _rig.Port.StartedLists);
    }
}
