using System.Globalization;
using System.Text;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.SharedMemory;

/// <summary>계약: 보고 주기가 든 머리말 예시를 네이티브(purplex-hostkit-tests, purplex-rpc-tests)와 같은 파일로 확인한다(LDAP-005 4.2절).</summary>
public sealed class ReportIntervalContractTests
{
    // Scenario: LDAP-005/S-06 LDAP 예시는 기본 보고 주기 30을 담고 양쪽이 같게 쓰고 읽는다
    [Theory]
    [Trait("Scenario", "LDAP-005/S-06")]
    [InlineData("sample-seq1", 1)]
    [InlineData("sample-seq2", 2)]
    public void Write_LdapSampleWithReportInterval30_ProducesTheSampleHeader(string sample, int sequence)
    {
        var window = new FakeSharedRuleWindow();
        var writer = new SharedRuleDocumentWriter(window, window, new SharedRuleSlotSettings(1, 65536, 30));
        if (sequence == 2)
        {
            writer.Write(SampleDocument("sample-seq1"));
        }

        var result = writer.Write(SampleDocument(sample));

        Assert.True(result.Succeeded);
        Assert.Equal((ulong)sequence, result.Sequence);
        Assert.Equal(ExpectedHeader(sample), window.Slice(0, SharedRuleLayout.HeaderSize));
    }

    // Scenario: LDAP-005/S-07 RPC 예시도 기본 보고 주기 30을 담고 양쪽이 같게 쓰고 읽는다
    [Fact]
    [Trait("Scenario", "LDAP-005/S-07")]
    public void Write_RpcDocumentWithReportInterval30_ProducesTheRpcSampleHeader()
    {
        var window = new FakeSharedRuleWindow();
        var writer = new SharedRuleDocumentWriter(window, window, new SharedRuleSlotSettings(1, 8192, 30));
        var document = Encoding.UTF8.GetBytes(ContractSamples.ReadText("rules/appendix-b/b2-1.canonical.json"));

        var result = writer.Write(document);

        Assert.True(result.Succeeded);
        Assert.Equal(1UL, result.Sequence);
        Assert.Equal(ExpectedHeader("rpc-seq1"), window.Slice(0, SharedRuleLayout.HeaderSize));
    }

    // Scenario: LDAP-005/S-08 설정한 보고 주기 10이 머리말을 거쳐 그대로 읽힌다
    [Fact]
    [Trait("Scenario", "LDAP-005/S-08")]
    public void Write_SampleOneWithReportInterval10_ProducesTheReport10SampleHeader()
    {
        var window = new FakeSharedRuleWindow();
        var writer = new SharedRuleDocumentWriter(window, window, new SharedRuleSlotSettings(1, 65536, 10));

        var result = writer.Write(SampleDocument("sample-seq1"));

        Assert.True(result.Succeeded);
        Assert.Equal(1UL, result.Sequence);
        Assert.Equal(ExpectedHeader("sample-seq1-report10"), window.Slice(0, SharedRuleLayout.HeaderSize));
    }

    private static byte[] SampleDocument(string sample) =>
        Encoding.UTF8.GetBytes(ContractSamples.ReadText($"shared-rule-memory/{sample}.doc"));

    private static byte[] ExpectedHeader(string sample)
    {
        var digits = new string(ContractSamples.ReadText($"shared-rule-memory/{sample}.hex").Where(Uri.IsHexDigit).ToArray());
        return Enumerable.Range(0, digits.Length / 2)
            .Select(index => byte.Parse(digits.AsSpan(index * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture))
            .ToArray();
    }
}
