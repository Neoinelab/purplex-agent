using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Probing;

/// <summary>
/// 주입할 수 없는 RPC 프로세스의 경고는 프로세스(PID와 생성 시각)마다 한 번이다(PORTAL-004 BR-42~BR-44).
/// 계약(Core.Probing): <c>UninjectableProcessWarnings(IAgentLog)</c>를 <c>ProbeOutcomeRecorder.Uninjectable</c>과
/// <c>RpcInjectionOptions.Uninjectable</c>이 함께 쓴다. <c>ClassifiedProcess.CreationTime</c>은 모르면 null이다.
/// </summary>
public sealed class UninjectableWarningTests
{
    private const string Csrss = "RPC 보호 프로세스(PPL 또는 Microsoft 서명 DLL만 허용)라 DLL을 주입하지 않습니다: csrss.exe(600)";
    private const string App32 = "RPC 32비트 프로세스라 DLL을 주입하지 않습니다: app32.exe(3000)";
    private const string Registry = "RPC 프로세스 정보를 읽지 못해 주입 대상인지 알 수 없습니다: Registry(100)";

    private static ClassifiedProcess Item(ProcessClass kind, int processId, string name) => new(kind, new RpcProcess(name, processId));

    private static ScanResult FirstScan(long csrssCreationTime = 1, bool includeCsrss = true)
    {
        var items = new List<ClassifiedProcess>
        {
            Item(ProcessClass.Wow64, 3000, "app32.exe") with { CreationTime = 5 },
            Item(ProcessClass.Unreadable, 100, "Registry"),
        };
        if (includeCsrss)
        {
            items.Add(Item(ProcessClass.Protected, 600, "csrss.exe") with { CreationTime = csrssCreationTime });
        }

        return ScanResult.Success(items);
    }

    private static string[] Sorted(IEnumerable<string> lines) => [.. lines.Order(StringComparer.Ordinal)];

    // Scenario: PORTAL-004/S-32 경고 로그는 프로세스마다 한 번이다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-32")]
    [InlineData("같은 조사 두 번 더", new string[0])]
    [InlineData("생성 시각이 다른 csrss", new[] { Csrss })]
    [InlineData("사라졌다 다시 보임", new[] { Csrss })]
    [InlineData("서비스 다시 시작", new[] { Csrss, App32, Registry })]
    public async Task Record_LaterScans_WarnsAgainOnlyForANewProcess(string change, string[] expected)
    {
        await using var rig = new ProbeRig();
        var recorder = Recorder(rig, out var log);
        recorder.Record(FirstScan());
        Assert.Equal(Sorted([Csrss, App32, Registry]), Sorted(log.Warnings));

        var before = log.Warnings.Count;
        switch (change)
        {
            case "같은 조사 두 번 더":
                recorder.Record(FirstScan());
                recorder.Record(FirstScan());
                break;
            case "생성 시각이 다른 csrss":
                recorder.Record(FirstScan(csrssCreationTime: 2));
                break;
            case "사라졌다 다시 보임":
                recorder.Record(FirstScan(includeCsrss: false));
                recorder.Record(FirstScan());
                break;
            default:
                recorder = Recorder(rig, out log);
                before = 0;
                recorder.Record(FirstScan());
                break;
        }

        Assert.Equal(Sorted(expected), Sorted(log.Warnings.Skip(before)));
    }

    // Scenario: PORTAL-004/S-32 경고 로그는 프로세스마다 한 번이다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-32")]
    public async Task Run_CandidateAlreadyWarnedByScan_DoesNotWarnAgain()
    {
        await using var rig = new RpcJobRig();
        rig.Recorder.Record(FirstScan());
        rig.Processes.Add(600, "csrss.exe", ProbeSamples.Protected());
        rig.Add(101);

        rig.Start();
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 1);

        Assert.Single(rig.Log.Warnings, Csrss);
    }

    // Scenario: PORTAL-004/S-32 경고 로그는 프로세스마다 한 번이다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-32")]
    public async Task Run_ProbeOff_WarnsOnceFromTheCandidatePath()
    {
        await using var rig = new RpcJobRig();
        rig.Processes.Add(600, "csrss.exe", ProbeSamples.Protected());
        rig.Processes.Add(3000, "app32.exe", ProbeSamples.Wow64());
        rig.Processes.Add(100, "Registry", ProbeSamples.Unreadable() with { CreationTime = null });
        rig.Add(101);
        rig.Start();
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 1);
        rig.Job.Offer(new ProcessEntry(600, "csrss.exe"));
        rig.Job.Offer(new ProcessEntry(100, "Registry"));
        rig.Add(102);

        rig.Offer(102);
        RpcJobRig.Until(() => rig.Attempt.Requests.Length == 2);

        Assert.Equal(Sorted([Csrss, App32, Registry]), Sorted(rig.Log.Warnings));
    }

    // Scenario: PORTAL-004/S-41 로그 문구가 4.5절과 같다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-41")]
    public async Task Record_Wow64WithEmptyName_WarnsWithQuestionMark()
    {
        await using var rig = new ProbeRig();
        var recorder = Recorder(rig, out var log);

        recorder.Record(ScanResult.Success([Item(ProcessClass.Wow64, 3000, string.Empty)]));

        Assert.Equal(["RPC 32비트 프로세스라 DLL을 주입하지 않습니다: ?(3000)"], log.Warnings);
    }

    private static ProbeOutcomeRecorder Recorder(ProbeRig rig, out ListAgentLog log)
    {
        log = new ListAgentLog();
        return new ProbeOutcomeRecorder(rig.Reasons, rig.Tracker, rig.Clock) { Uninjectable = new UninjectableProcessWarnings(log) };
    }
}
