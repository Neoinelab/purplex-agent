using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Probing;

/// <summary>
/// 주입 조사 한 번(RPC-002 3.1·3.2절). 계약: <c>InjectionScanner(IProcessInfoPort, ScanTarget).Scan(CancellationToken)</c>은 <see cref="ScanResult"/>를 돌려준다.
/// 취소는 결과가 아니라 <see cref="OperationCanceledException"/>이고, 그 밖의 예외는 실패 결과가 된다.
/// </summary>
public sealed class InjectionScannerTests
{
    private readonly FakeProcessInfoPort _port = new(TimeProvider.System);

    // Scenario: RPC-002/S-03 조사 작업의 우리 DLL 이름은 RpcHookDllPath의 파일 이름을 따른다
    [Fact]
    [Trait("Scenario", "RPC-002/S-03")]
    public void Scan_HookPathWithCustomFileName_RecognizesThatDll()
    {
        _port.Add(1234, "spoolsv.exe", ProbeSamples.Readable("rpcrt4.dll", "custom-rpc.dll"));
        var scanner = new InjectionScanner(_port, ScanTarget.FromHookPath(@"D:\pk\custom-rpc.dll", ProbeSamples.SelfPid, ProbeSamples.SelfPath));

        var result = scanner.Scan(CancellationToken.None);

        Assert.Equal(1, result.CountOf(ProcessClass.Injected));
        Assert.Equal(0, result.CountOf(ProcessClass.Missing));
    }

    // Scenario: RPC-002/S-04 PID 0과 4는 세지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-04")]
    public void Scan_PidZeroAndFour_AreNotCounted()
    {
        _port.Add(0, "Idle", ProbeSamples.Unreadable());
        _port.Add(4, "System", ProbeSamples.Unreadable());

        var result = Scan();

        Assert.All(Enum.GetValues<ProcessClass>(), kind => Assert.Equal(0, result.CountOf(kind)));
    }

    // Scenario: RPC-002/S-05 조사하는 프로세스 자신은 세지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-05")]
    public void Scan_SelfProcess_IsNotCounted()
    {
        _port.Add(ProbeSamples.SelfPid, "purplex-agent.exe", ProbeSamples.Missing() with { ImagePath = ProbeSamples.SelfPath });

        var result = Scan();

        Assert.Equal(0, result.CountOf(ProcessClass.Missing));
    }

    // Scenario: RPC-002/S-06 자기와 이미지 경로가 같은 다른 프로세스도 세지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-06")]
    public void Scan_OtherProcessWithSameImagePathIgnoringCase_IsNotCounted()
    {
        _port.Add(900, "PURPLEX-AGENT.EXE", ProbeSamples.Missing() with { ImagePath = @"c:\program files\purplexagent\PURPLEX-AGENT.EXE" });

        var result = Scan();

        Assert.Equal(0, result.CountOf(ProcessClass.Missing));
    }

    // Scenario: RPC-002/S-07 조사 중 끝난 프로세스는 세지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-07")]
    public void Scan_ProcessGoneWhileReading_IsNotCounted()
    {
        _port.AddGone(1300, "gone.exe");

        var result = Scan();

        Assert.Equal(0, result.CountOf(ProcessClass.Unreadable));
    }

    // Scenario: RPC-002/S-08 결과 목록은 PID 오름차순이다
    [Fact]
    [Trait("Scenario", "RPC-002/S-08")]
    public void Scan_MissingProcesses_AreListedByAscendingPid()
    {
        _port.Add(2210, "svchost.exe", ProbeSamples.Missing());
        _port.Add(1234, "spoolsv.exe", ProbeSamples.Missing());
        _port.Add(3000, "dllhost.exe", ProbeSamples.Missing());

        var result = Scan();

        var listed = result.Of(ProcessClass.Missing).Select(p => (p.ProcessId, p.Name));
        Assert.Equal([(1234L, "spoolsv.exe"), (2210L, "svchost.exe"), (3000L, "dllhost.exe")], listed);
    }

    // Scenario: RPC-002/S-09 분류별 수와 목록 길이가 같다
    [Fact]
    [Trait("Scenario", "RPC-002/S-09")]
    public void Scan_MixedProcesses_CountsEachClassAndSkipsNonRpc()
    {
        AddMany(3, 1000, ProbeSamples.Injected);
        AddMany(2, 2000, ProbeSamples.Missing);
        AddMany(1, 3000, ProbeSamples.Protected);
        AddMany(1, 4000, ProbeSamples.Wow64);
        AddMany(2, 5000, ProbeSamples.Unreadable);
        AddMany(5, 6000, () => ProbeSamples.Readable("ntdll.dll"));

        var result = Scan();

        Assert.Equal([3, 2, 1, 1, 2], CountsInOrder(result));
        Assert.All(Enum.GetValues<ProcessClass>(), kind => Assert.Equal(result.CountOf(kind), result.Of(kind).Count));
    }

    // Scenario: RPC-002/S-10 목록 실패와 예외의 원인 글자
    [Theory]
    [Trait("Scenario", "RPC-002/S-10")]
    [InlineData(5, "프로세스 목록을 읽지 못했습니다 (오류 5)")]
    [InlineData(0, "조사 중 예외 (InvalidOperationException)")]
    public void Scan_ListFails_ResultIsFailureWithReasonText(int errorCode, string reason)
    {
        _port.ListErrorCode = errorCode;
        if (errorCode == 0)
        {
            _port.FailNextListWith(new InvalidOperationException("내부 사정"));
        }

        var result = Scan();

        Assert.False(result.Succeeded);
        Assert.Equal(reason, result.FailureReason);
    }

    // Scenario: RPC-002/S-11 예외 메시지는 원인 글자에 넣지 않는다
    [Fact]
    [Trait("Scenario", "RPC-002/S-11")]
    public void Scan_ExceptionMessageWithUserPath_IsNotInReason()
    {
        _port.FailNextListWith(new InvalidOperationException(@"C:\Users\alice\secret"));

        var result = Scan();

        Assert.DoesNotContain("alice", result.FailureReason, StringComparison.Ordinal);
    }

    private ScanResult Scan()
    {
        var target = ScanTarget.FromHookPath(ProbeSamples.HookPath, ProbeSamples.SelfPid, ProbeSamples.SelfPath);
        return new InjectionScanner(_port, target).Scan(CancellationToken.None);
    }

    private void AddMany(int count, int firstPid, Func<ProcessDetail> detail)
    {
        for (var index = 0; index < count; index++)
        {
            _port.Add(firstPid + index, $"p{firstPid + index}.exe", detail());
        }
    }

    private static int[] CountsInOrder(ScanResult result) =>
    [
        result.CountOf(ProcessClass.Injected),
        result.CountOf(ProcessClass.Missing),
        result.CountOf(ProcessClass.Protected),
        result.CountOf(ProcessClass.Wow64),
        result.CountOf(ProcessClass.Unreadable),
    ];
}
