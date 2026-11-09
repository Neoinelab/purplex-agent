using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Offsets;

/// <summary>
/// PE 해석 계약: <c>new PeImageReader().Read(ReadOnlySpan&lt;byte&gt;)</c>가 <c>PeImage</c>를 돌려준다.
/// <c>PeImage.Exports</c>는 <c>IReadOnlyDictionary&lt;string, uint&gt;</c>(이름 -> 위치)이고, 읽지 못하면 비어 있다.
/// </summary>
public sealed class PeImageReaderTests
{
    private static readonly Dictionary<string, uint> ThreeExports = new(StringComparer.Ordinal)
    {
        ["Alpha"] = 0x1010,
        ["Beta"] = 0x1020,
        ["Gamma"] = 0x1030,
    };

    // Scenario: LDAP-002/S-11 시험 PE의 export 표를 읽는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-11")]
    public void Read_PeWithThreeExports_ReturnsEachNameWithItsPosition()
    {
        var image = new PeImageReader().Read(TestPe.Build(ThreeExports));

        Assert.Equal(3, image.Exports.Count);
        Assert.Equal(0x1010u, image.Exports["Alpha"]);
        Assert.Equal(0x1020u, image.Exports["Beta"]);
        Assert.Equal(0x1030u, image.Exports["Gamma"]);
    }

    // Scenario: LDAP-002/S-12 읽지 못하는 PE는 찾지 못한 것으로 둔다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-12")]
    [InlineData("32비트 PE")]
    [InlineData("잘린 파일")]
    [InlineData("PE 머리말 식별자가 틀린 파일")]
    public void Read_UnreadablePe_FindsNoNames(string input)
    {
        var bytes = input switch
        {
            "32비트 PE" => TestPe.Build32Bit(ThreeExports),
            "잘린 파일" => TestPe.Truncated(ThreeExports),
            _ => TestPe.WithWrongSignature(ThreeExports),
        };

        var image = new PeImageReader().Read(bytes);

        Assert.Empty(image.Exports);
    }
}
