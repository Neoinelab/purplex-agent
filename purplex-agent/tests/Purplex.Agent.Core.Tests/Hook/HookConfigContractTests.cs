using System.Globalization;
using System.Text;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Hook;

/// <summary>계약: C#이 P/Invoke로 만든 후킹 설정 문서가 contracts/hook-config/ 예시와 같다. 실제 purplex-rules.dll을 쓴다. offsets.tsv는 "키 TAB 값" 줄 16개다.</summary>
public sealed class HookConfigContractTests
{
    // Scenario: LDAP-001/S-11 같은 입력이면 C#과 네이티브가 같은 문서를 얻는다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-11")]
    [Trait("Scenario", "LDAP-003/S-02")]
    [InlineData("ldap-empty", "ldap-empty")]
    [InlineData("appendix-b/b1-1", "b1-1")]
    public void Build_ContractInputs_ProducesTheSampleDocumentAndHash(string rules, string document)
    {
        var ruleSet = Encoding.UTF8.GetBytes(ContractSamples.ReadText($"rules/{rules}.canonical.json"));
        var offsets = ReadOffsets(ContractSamples.ReadText("hook-config/offsets.tsv"));
        var logPath = ContractSamples.ReadText("hook-config/log-path.txt");
        using var builder = new NativeHookConfigBuilder(AppContext.BaseDirectory);

        var result = builder.Build(ruleSet, offsets, logPath);

        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal(ContractSamples.ReadText($"hook-config/{document}.hook-config.json"), Encoding.UTF8.GetString(result.Document.Span));
        Assert.Equal(ContractSamples.ReadText($"hook-config/{document}.hook-config.hash"), result.Hash.ToString("x16", CultureInfo.InvariantCulture));
        Assert.Equal(4, result.Kind);
    }

    private static HookOffsets ReadOffsets(string tsv)
    {
        var byName = tsv.Split('\n')
            .Select(line => line.Split('\t'))
            .ToDictionary(cells => cells[0], cells => uint.Parse(cells[1], CultureInfo.InvariantCulture));
        return new HookOffsets(HookOffsets.KeyNames.Select(name => byName[name]).ToList());
    }
}
