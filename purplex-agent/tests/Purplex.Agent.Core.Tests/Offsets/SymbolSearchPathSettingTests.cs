using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Offsets;

/// <summary>설정 계약: <c>AgentSettings.SymbolSearchPath</c>(string)가 설정 키 <c>Agent:SymbolSearchPath</c>를 읽는다(스펙 4.2절).</summary>
public sealed class SymbolSearchPathSettingTests
{
    private static readonly SettingsContext Context = new()
    {
        ProgramDataDirectory = @"D:\pd",
        ProgramFilesDirectory = @"D:\pf",
        MachineName = "DC01",
    };

    private static AgentSettingsResult Read(string? pathValue)
    {
        var values = new Dictionary<string, string?>();
        if (pathValue is not null)
        {
            values["Agent:SymbolSearchPath"] = pathValue;
        }

        return AgentSettingsFactory.Create(values, Context);
    }

    private static string PathReceivedBySymbolPort(AgentSettings settings)
    {
        var symbols = new FakeSymbols();
        var image = TestPe.Build(OffsetCandidates.ExportsExcept(["init"]));
        var calculator = new FunctionOffsetCalculator(FakeNtdsaiFile.Containing(image), symbols, new ListAgentLog());

        calculator.Calculate(settings.SymbolSearchPath);

        return Assert.Single(symbols.Opened).SearchPath;
    }

    // Scenario: LDAP-002/S-15 SymbolSearchPath 값을 그대로 쓴다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-15")]
    public void Read_KeyMissing_PassesDefaultPathToSymbolPort()
    {
        var result = Read(null);

        Assert.Empty(result.Errors);
        Assert.Equal(@"srv*C:\Symbols*https://msdl.microsoft.com/download/symbols", PathReceivedBySymbolPort(result.Settings!));
    }

    // Scenario: LDAP-002/S-15 SymbolSearchPath 값을 그대로 쓴다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-15")]
    public void Read_CustomPath_PassesItUnchangedToSymbolPort()
    {
        var result = Read(@"srv*D:\S");

        Assert.Empty(result.Errors);
        Assert.Equal(@"srv*D:\S", PathReceivedBySymbolPort(result.Settings!));
    }

    // Scenario: LDAP-002/S-15 SymbolSearchPath 값을 그대로 쓴다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-15")]
    public void Read_BlankPath_ReportsOneSettingsError()
    {
        var result = Read("   ");

        var message = Assert.Single(result.Errors);
        Assert.Equal("설정 오류: Agent:SymbolSearchPath 값 '   '이(가) 올바르지 않습니다 (허용: 비어 있지 않은 심볼 경로)", message);
        Assert.Null(result.Settings);
    }
}
