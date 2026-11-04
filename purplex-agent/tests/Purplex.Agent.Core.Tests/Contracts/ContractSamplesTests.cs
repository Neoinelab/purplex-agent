using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Contracts;

public sealed class ContractSamplesTests
{
    [Theory]
    [Trait("Scenario", "AGT-001/S-32")]
    [InlineData("x\r\ny\r\n", "x\ny")]
    [InlineData("x\ny\n\n", "x\ny")]
    [InlineData("x\ny", "x\ny")]
    public void Read_SampleTwoLevelsAbove_NormalizesLineEndsAndTrailingNewlines(string raw, string expected)
    {
        using var folder = new TempFolder();
        folder.Write("contracts/sample/a.txt", raw);
        var start = folder.CreateDirectory("work/deep");

        var text = ContractSamples.ReadText("sample/a.txt", start);

        Assert.Equal(expected, text);
    }

    [Fact]
    [Trait("Scenario", "AGT-001/S-32")]
    public void Read_NoContractsFolderAbove_FailsWithStartLocationInMessage()
    {
        using var folder = new TempFolder();
        var start = folder.CreateDirectory("work/deep");

        var exception = Assert.Throws<DirectoryNotFoundException>(() => ContractSamples.ReadText("sample/a.txt", start));

        Assert.Equal($"contracts/ 폴더를 찾지 못했습니다 (시작: {start})", exception.Message);
    }
}
