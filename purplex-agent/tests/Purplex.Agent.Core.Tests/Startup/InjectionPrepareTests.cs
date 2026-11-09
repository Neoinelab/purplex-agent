using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Startup;

/// <summary>
/// 주입 전 준비(BR-27~30). 계약: <c>InjectionPreparer.PrepareAsync(HookDocument? firstDocument, CancellationToken)</c>가
/// <c>PreparationResult</c>(<c>bool Succeeded</c>, <c>IReadOnlyList&lt;string&gt; FailedStages</c>)를 돌려준다.
/// 단계 이름은 순서대로 "제거 신호", "규칙 문서", "파이프"이고, 실패해도 나머지 단계를 계속한다.
/// </summary>
public sealed class InjectionPrepareTests
{
    private static readonly string[] AllSteps = ["제거 신호 끄기", "첫 문서 쓰기", "파이프 서버 시작"];

    // Scenario: LDAP-002/S-27 준비는 제거 신호, 첫 문서, 파이프 순서이다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-27")]
    public async Task PrepareAsync_AllPortsSucceed_CallsInOrderAndEndsAfterPipeFirstCreate()
    {
        var rig = new StartupRig();
        rig.Pipe.Gate = new TaskCompletionSource<bool>();

        var preparing = rig.Preparer.PrepareAsync(Documents.A, CancellationToken.None);
        await Task.Delay(100);
        var finishedBeforeFirstCreate = preparing.IsCompleted;
        rig.Pipe.Gate.SetResult(true);
        var result = await preparing.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.False(finishedBeforeFirstCreate);
        Assert.Equal(AllSteps, rig.Order.Calls);
        Assert.True(result.Succeeded);
    }

    // Scenario: LDAP-002/S-28 준비 단계가 실패해도 나머지를 계속하고 주입하지 않는다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-28")]
    [InlineData("제거 신호 끄기", "제거 신호")]
    [InlineData("첫 문서 쓰기", "규칙 문서")]
    [InlineData("파이프의 첫 만들기", "파이프")]
    [InlineData("제거 신호와 파이프", "제거 신호, 파이프")]
    public void RunAsync_PreparationStageFails_ContinuesOtherStagesAndDoesNotInject(string failed, string stage)
    {
        var rig = new StartupRig();
        rig.Unload.FailureText = failed.StartsWith("제거 신호", StringComparison.Ordinal) ? "제거 신호 실패 흉내" : null;
        rig.Sink.Fails = failed == "첫 문서 쓰기";
        rig.Pipe.FirstCreateSucceeds = !failed.Contains("파이프", StringComparison.Ordinal);
        rig.Port.DllLoaded = false;

        rig.Finish(rig.RunAsync(Documents.A));

        Assert.Equal(AllSteps, rig.Order.Calls.Where(call => AllSteps.Contains(call)));
        Assert.Equal(0, rig.AttemptCalls);
        Assert.Empty(rig.Path.Marker.Writes);
        Assert.Equal($"{PathRig.InjectionPrefix}주입 준비 실패 ({stage})", rig.Path.InjectionReason);
    }

    // Scenario: LDAP-002/S-29 첫 문서가 없으면 쓰지 않고 다른 준비는 계속한다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-29")]
    public void RunAsync_NoFirstDocument_SkipsMemoryWriteButStillPreparesSignalAndPipe()
    {
        var rig = new StartupRig();
        rig.Port.DllLoaded = false;

        rig.Finish(rig.RunAsync(firstDocument: null));

        Assert.Equal(0, rig.Order.CountOf("첫 문서 쓰기"));
        Assert.Equal(1, rig.Order.CountOf("제거 신호 끄기"));
        Assert.Equal(1, rig.Order.CountOf("파이프 서버 시작"));
        Assert.Equal(0, rig.AttemptCalls);
    }
}
