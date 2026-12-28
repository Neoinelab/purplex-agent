using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Offsets;

public sealed class ImageBuildTests
{
    private static readonly TestPeLayout Layout = new() { TimeDateStamp = 0x11223344, ImageSize = 0x20000, CheckSum = 0x55667788 };
    private static readonly ImageBuild Expected = new(0x11223344, 0x20000, 0x55667788);

    // Scenario: LDAP-002/S-80 PE 머리말에서 빌드 정보를 읽는다
    [Theory]
    [Trait("Scenario", "LDAP-002/S-80")]
    [InlineData("시험 PE 전체", true)]
    [InlineData("앞 512바이트만", true)]
    [InlineData("32비트 PE", false)]
    [InlineData("PE 머리말 식별자가 틀린 파일", false)]
    [InlineData("앞 64바이트만", false)]
    public void ReadBuild_Header_ReturnsThreeValuesOrNull(string input, bool readable)
    {
        var exports = OffsetCandidates.ExportsExcept([]);
        var whole = TestPe.Build(exports, Layout);
        var bytes = input switch
        {
            "시험 PE 전체" => whole,
            "앞 512바이트만" => whole[..512],
            "32비트 PE" => TestPe.Build32Bit(exports),
            "PE 머리말 식별자가 틀린 파일" => TestPe.WithWrongSignature(exports),
            _ => whole[..64],
        };

        var build = PeImageReader.ReadBuild(bytes);

        Assert.Equal(readable ? Expected : null, build);
    }

    // Scenario: LDAP-002/S-81 함수 위치는 계산에 쓴 파일의 빌드 정보를 함께 가진다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-81")]
    public void Calculate_AllKeysFound_CarriesBuildOfTheSameFile()
    {
        var file = FakeNtdsaiFile.Containing(TestPe.Build(OffsetCandidates.ExportsExcept([]), Layout));

        var offsets = new FunctionOffsetCalculator(file, new FakeSymbols(), new ListAgentLog()).Calculate("srv*C:\\Symbols");

        Assert.NotNull(offsets);
        Assert.Equal(Expected, offsets.Build);
    }

    // 심볼 조회는 파일을 다시 연다. 그사이 파일이 바뀌면 새 파일의 위치에 옛 파일의 빌드 정보가 붙는다.
    [Theory]
    [InlineData("바뀌지 않음", true, null)]
    [InlineData("다른 빌드로 바뀜", false, "심볼을 찾는 동안 파일이 바뀌었습니다")]
    [InlineData("다시 읽지 못함", false, "다른 프로그램이 쓰는 중")]
    public void 심볼을_찾는_동안_파일이_바뀌면_함수_위치를_쓰지_않는다(string change, bool found, string? error)
    {
        var exports = OffsetCandidates.ExportsExcept(["init"]);
        var before = TestPe.Build(exports, Layout);
        var later = change switch
        {
            "바뀌지 않음" => FakeNtdsaiFile.Containing(before),
            "다른 빌드로 바뀜" => FakeNtdsaiFile.Containing(TestPe.Build(exports, new TestPeLayout { TimeDateStamp = 1, ImageSize = 0x20000, CheckSum = 2 })),
            _ => FakeNtdsaiFile.Failing(new IOException("다른 프로그램이 쓰는 중")),
        };
        var symbols = new FakeSymbols();
        symbols.Known[OffsetCandidates.ByKey["init"][0]] = 0x1100;

        var inspection = new FunctionOffsetCalculator(FakeNtdsaiFile.Replaced(before, later), symbols, new ListAgentLog()).Inspect("srv*C:\\Symbols");

        Assert.Equal(found, inspection.Offsets is not null);
        Assert.Equal(error, inspection.ReadError);
        Assert.Equal(found ? 0 : HookOffsets.KeyNames.Count, inspection.MissingKeys.Count);
    }
}
