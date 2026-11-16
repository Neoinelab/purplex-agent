using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Core.Tests.Probing;

/// <summary>프로세스 하나를 다섯 분류 중 하나로 나누는 순수 규칙(RPC-002 3.1절). 계약: <c>ProcessClassifier.Classify(ProcessDetail, string ourDllName)</c>는 <c>ProcessClass?</c>(null이면 세지 않음).</summary>
public sealed class ProcessClassifierTests
{
    private const string OurDll = "purplex-rpc.dll";

    // Scenario: RPC-002/S-01 표의 위에서부터 처음 맞는 줄로 나눈다
    [Theory]
    [Trait("Scenario", "RPC-002/S-01")]
    [InlineData("no", "no", "R,P", ProcessClass.Injected)]
    [InlineData("yes", "no", "X", ProcessClass.Protected)]
    [InlineData("yes", "no", "R,P", ProcessClass.Injected)]
    [InlineData("no", "yes", "R", ProcessClass.Wow64)]
    [InlineData("no", "yes", "X", ProcessClass.Unreadable)]
    [InlineData("no", "no", "X", ProcessClass.Unreadable)]
    [InlineData("no", "no", "R", ProcessClass.Missing)]
    [InlineData("no", "no", "", null)]
    [InlineData("unknown", "unknown", "R", ProcessClass.Unreadable)]
    public void Classify_FirstMatchingRowWins(string isProtected, string isWow64, string modules, ProcessClass? expected)
    {
        var detail = new ProcessDetail
        {
            IsProtected = Tri(isProtected),
            IsWow64 = Tri(isWow64),
            CanReceiveRules = true,
            Modules = Modules(modules),
        };

        var actual = ProcessClassifier.Classify(detail, OurDll);

        Assert.Equal(expected, actual);
    }

    // Scenario: RPC-002/S-02 모듈 이름은 대소문자를 무시하고 비교한다
    [Fact]
    [Trait("Scenario", "RPC-002/S-02")]
    public void Classify_ModuleNamesInOtherCase_AreStillRecognized()
    {
        var detail = new ProcessDetail { IsProtected = false, IsWow64 = false, Modules = new ModuleList(["RPCRT4.DLL", "Purplex-Rpc.dll"], 0) };

        var actual = ProcessClassifier.Classify(detail, OurDll);

        Assert.Equal(ProcessClass.Injected, actual);
    }

    private static bool? Tri(string text) => text switch
    {
        "yes" => true,
        "no" => false,
        _ => null,
    };

    private static ModuleList Modules(string codes) => codes switch
    {
        "X" => new ModuleList(null, 5),
        "" => new ModuleList(["ntdll.dll"], 0),
        _ => new ModuleList([.. codes.Split(',').Select(code => code == "R" ? "rpcrt4.dll" : OurDll)], 0),
    };
}
