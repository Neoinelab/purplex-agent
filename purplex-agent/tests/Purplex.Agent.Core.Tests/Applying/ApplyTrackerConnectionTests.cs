using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

public sealed class ApplyTrackerConnectionTests
{
    // 단계 글자: C 연결, D 끊김, +N N초 지남(1초마다 시간 초과를 확인한다)
    // Scenario: LDAP-001/S-49 DLL이 연결돼 있는 동안만 시간을 잰다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-49")]
    [InlineData(false, "+3600", 0, false)]
    [InlineData(false, "C +9", 0, false)]
    [InlineData(false, "C +10", 1, false)]
    [InlineData(false, "C +40", 3, true)]
    [InlineData(true, "+9 D +3600", 0, false)]
    [InlineData(true, "+9 D C +9", 0, false)]
    [InlineData(true, "+9 D C +10", 1, false)]
    [InlineData(true, "+9 D C +40", 3, true)]
    public void CheckTimeout_CountsOnlyWhileConnected(bool connectedAtWrite, string steps, int rewrites, bool expectNoResponse)
    {
        var rig = new TrackerRig(firstSequence: 8, connected: connectedAtWrite);
        rig.Tracker.Publish(Documents.B, ApplyOrigin.OperatorEdit);
        var decided = false;

        foreach (var step in steps.Split(' '))
        {
            if (step == "C")
            {
                rig.Tracker.SetConnected(true);
            }
            else if (step == "D")
            {
                rig.Tracker.SetConnected(false);
            }
            else
            {
                var seconds = int.Parse(step.TrimStart('+'), System.Globalization.CultureInfo.InvariantCulture);
                decided |= rig.Run(seconds).Any(outcome => outcome.Result == ApplyResult.TimedOut);
            }
        }

        Assert.Equal(rewrites, rig.Effects.Writes.Count - 1);
        Assert.Equal(expectNoResponse, decided);
    }
}
