using System.Text;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Hook;

/// <summary>실제 purplex-rules.dll로 후킹 설정 문서를 만들어 이력에 넘길 UpdatedAt을 확인한다.</summary>
public sealed class HookDocumentUpdatedAtTests : IDisposable
{
    private static readonly DateTimeOffset FileModified = new(2026, 11, 5, 1, 2, 3, TimeSpan.Zero);

    private readonly NativeRuleDocumentValidator _native = new(AppContext.BaseDirectory);
    private readonly NativeHookConfigBuilder _builder = new(AppContext.BaseDirectory);

    /// <summary>contracts/hook-config/offsets.tsv의 함수 위치(버전 값이 허용 범위 안이다).</summary>
    private sealed class ContractOffsets : IHookOffsetsSource
    {
        public HookOffsets? Find()
        {
            var byName = ContractSamples.ReadText("hook-config/offsets.tsv").Split('\n')
                .Select(line => line.Split('\t'))
                .ToDictionary(cells => cells[0], cells => uint.Parse(cells[1], System.Globalization.CultureInfo.InvariantCulture));
            return new HookOffsets(HookOffsets.KeyNames.Select(name => byName[name]).ToList());
        }
    }

    public void Dispose()
    {
        _native.Dispose();
        _builder.Dispose();
    }

    // Scenario: LDAP-001/S-92 후킹 설정 문서는 규칙 묶음의 updatedAt을 이력에 넘긴다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-92")]
    [InlineData("{\"apiVersion\":\"purplex/v1\",\"kind\":\"LdapRuleSet\",\"metadata\":{\"updatedAt\":\"2026-11-02T09:00:00Z\"},\"rules\":[]}", "2026-11-02T09:00:00Z")]
    [InlineData("{\"apiVersion\":\"purplex/v1\",\"kind\":\"LdapRuleSet\",\"rules\":[]}", "2026-11-05T01:02:03Z")]
    public void Create_RuleFile_CarriesUpdatedAtOfRuleSetOrFileModifiedTime(string ruleFile, string expectedUtc)
    {
        var pipeline = new RuleNormalizationPipeline(_native, _native, new ScriptedRules());
        var options = new HookDocumentOptions { Offsets = new ContractOffsets(), ProgramDataDirectory = @"C:\ProgramData\PurpleXAgent" };
        var factory = new HookDocumentFactory(pipeline, _builder, options);

        var outcome = factory.Create(new RuleFileContent(Encoding.UTF8.GetBytes(ruleFile), FileModified));

        Assert.NotNull(outcome.Document);
        Assert.Equal(DateTimeOffset.Parse(expectedUtc, System.Globalization.CultureInfo.InvariantCulture), outcome.Document.UpdatedAt);
    }
}
