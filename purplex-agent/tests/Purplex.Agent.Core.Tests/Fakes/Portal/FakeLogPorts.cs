using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Tests.Fakes.Portal;

/// <summary>
/// 로그 폴더 드라이브 사용률 가짜(PORTAL-003 BR-55). 사용률 또는 실패를 테스트가 정한다.
/// 전체 10000 단위로 만들어 소수점 둘째 자리까지 정확히 표현한다. Service.Tests도 링크해서 쓴다.
/// </summary>
public sealed class FakeLogDrive : ILogDriveUsage
{
    private int _reads;

    public FakeLogDrive(double usedPercent = 50)
    {
        UsedPercent = usedPercent;
    }

    public double UsedPercent { get; set; }

    /// <summary>값이 있으면 읽을 때 이 예외를 던진다(사용률을 구하지 못함).</summary>
    public Exception? Failure { get; set; }

    public int Reads => Volatile.Read(ref _reads);

    public DiskSpace Read()
    {
        Interlocked.Increment(ref _reads);
        if (Failure is not null)
        {
            throw Failure;
        }

        var used = (long)Math.Round(UsedPercent * 100);
        return new DiskSpace(10000, 10000 - used);
    }
}

/// <summary>수준 바꾸기 포트 가짜. 바꾼 수준을 그대로 들고 있다.</summary>
public sealed class FakeLogLevelControl : ILogLevelControl
{
    public FakeLogLevelControl(AgentLogLevel current)
    {
        Current = current;
    }

    public AgentLogLevel Current { get; private set; }

    public void Apply(AgentLogLevel level) => Current = level;
}
