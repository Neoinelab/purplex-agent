using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Applying;

public sealed class ApplyTrackerConnectionTests
{
    // 단계 글자: C 연결, D 끊김, +N N초 지남(지날 때마다 시간 초과를 확인한다)
    // Scenario: LDAP-001/S-49 DLL이 연결돼 있는 동안만 시간을 잰다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-49")]
    [InlineData(false, "+3600", false)]
    [InlineData(false, "C +9", false)]
    [InlineData(false, "C +10", true)]
    [InlineData(true, "+9 D +3600", false)]
    [InlineData(true, "+9 D C +9", false)]
    [InlineData(true, "+9 D C +10", true)]
    public void CheckTimeout_CountsOnlyWhileConnected(bool connectedAtWrite, string steps, bool expectTimeout)
    {
        var rig = new TrackerRig(firstSequence: 8, connected: connectedAtWrite);
        rig.Tracker.Publish(Documents.B, ApplyOrigin.OperatorEdit);
        var timedOut = false;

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
                rig.Clock.Advance(TimeSpan.FromSeconds(int.Parse(step.TrimStart('+'), System.Globalization.CultureInfo.InvariantCulture)));
            }

            timedOut |= rig.Tracker.CheckTimeout().Result == ApplyResult.TimedOut;
        }

        Assert.Equal(expectTimeout, timedOut);
    }
}
