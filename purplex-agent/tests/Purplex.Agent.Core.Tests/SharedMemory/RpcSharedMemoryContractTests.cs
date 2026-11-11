using System.Globalization;
using System.Text;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.SharedMemory;

/// <summary>계약: contracts/shared-rule-memory/rpc-seq1.hex를 네이티브(purplex-rpc-tests)와 같은 파일로 확인한다.</summary>
public sealed class RpcSharedMemoryContractTests
{
    // Scenario: RPC-001/S-05 RPC 머리말 예시를 양쪽이 같게 만들고 읽는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-05")]
    public void Write_B21Document_ProducesTheRpcSampleHeader()
    {
        var window = new FakeSharedRuleWindow();
        var writer = new SharedRuleDocumentWriter(window, window, new SharedRuleSlotSettings(1, 8192));
        var document = Encoding.UTF8.GetBytes(ContractSamples.ReadText("rules/appendix-b/b2-1.canonical.json"));
        var expectedHeader = ParseHex(ContractSamples.ReadText("shared-rule-memory/rpc-seq1.hex"));

        var result = writer.Write(document);

        Assert.True(result.Succeeded);
        Assert.Equal(1UL, result.Sequence);
        Assert.Equal(128, expectedHeader.Length);
        Assert.Equal(expectedHeader, window.Slice(0, SharedRuleLayout.HeaderSize));
        Assert.Equal(document, window.Document(1, document.Length));
    }

    private static byte[] ParseHex(string text)
    {
        var digits = new string(text.Where(Uri.IsHexDigit).ToArray());
        return Enumerable.Range(0, digits.Length / 2)
            .Select(index => byte.Parse(digits.AsSpan(index * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture))
            .ToArray();
    }
}
