using System.Globalization;
using System.Text;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.SharedMemory;

/// <summary>계약: contracts/shared-rule-memory/ 예시를 네이티브(purplex-hostkit-tests)와 같은 파일로 확인한다. .hex는 머리말 128바이트의 16진수 글자(공백 무시)다.</summary>
public sealed class SharedRuleMemoryContractTests
{
    // Scenario: LDAP-001/S-01 머리말 예시 파일을 양쪽이 같게 만들고 읽는다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-01")]
    [InlineData("sample-seq1", 1, 1048704)]
    [InlineData("sample-seq2", 2, 128)]
    public void Write_SampleDocument_ProducesTheSampleHeaderAndPlacesDocument(string sample, int sequence, int offset)
    {
        var window = new FakeSharedRuleWindow();
        var writer = new SharedRuleDocumentWriter(window, window, new SharedRuleSlotSettings(1, 65536));
        var expectedHeader = ParseHex(ContractSamples.ReadText($"shared-rule-memory/{sample}.hex"));
        var document = Encoding.UTF8.GetBytes(ContractSamples.ReadText($"shared-rule-memory/{sample}.doc"));

        // 예시 seq2는 seq1 문서가 먼저 쓰인 메모리에 이어 쓴 결과다.
        if (sequence == 2)
        {
            writer.Write(Encoding.UTF8.GetBytes(ContractSamples.ReadText("shared-rule-memory/sample-seq1.doc")));
        }

        var result = writer.Write(document);

        Assert.True(result.Succeeded);
        Assert.Equal((ulong)sequence, result.Sequence);
        Assert.Equal(128, expectedHeader.Length);
        Assert.Equal(expectedHeader, window.Slice(0, SharedRuleLayout.HeaderSize));
        Assert.Equal(document, window.Slice(offset, document.Length));
    }

    private static byte[] ParseHex(string text)
    {
        var digits = new string(text.Where(Uri.IsHexDigit).ToArray());
        return Enumerable.Range(0, digits.Length / 2)
            .Select(index => byte.Parse(digits.AsSpan(index * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture))
            .ToArray();
    }
}
