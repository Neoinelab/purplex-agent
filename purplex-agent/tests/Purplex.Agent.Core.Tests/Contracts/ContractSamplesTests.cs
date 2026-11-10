using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Contracts;

public sealed class ContractSamplesTests
{
    // Scenario: AGT-001/S-32 C# fixture 리더의 정리 규칙은 네이티브와 같다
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

    // Scenario: AGT-001/S-32 C# fixture 리더의 정리 규칙은 네이티브와 같다
    [Fact]
    [Trait("Scenario", "AGT-001/S-32")]
    public void Read_NoContractsFolderAbove_FailsWithStartLocationInMessage()
    {
        using var folder = new TempFolder();
        // 샌드박스의 임시 폴더가 저장소 안에 있어도 상위 contracts를 찾지 않게 한다.
        var start = Path.GetPathRoot(folder.Root)!;

        var exception = Assert.Throws<DirectoryNotFoundException>(() => ContractSamples.ReadText("sample/a.txt", start));

        Assert.Equal($"contracts/ 폴더를 찾지 못했습니다 (시작: {start})", exception.Message);
    }
}
