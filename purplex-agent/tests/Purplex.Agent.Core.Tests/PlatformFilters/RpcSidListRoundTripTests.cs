using System.Globalization;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Infrastructure.PlatformFilters;
using static Purplex.Agent.Core.Tests.PlatformFilters.PlatformDocuments;

namespace Purplex.Agent.Core.Tests.PlatformFilters;

/// <summary>
/// <c>sid</c> 목록의 Windows 조건 값 왕복(RPC-007 BR-15~BR-17). Infrastructure의 internal 형식을 쓰며 Windows 필터 엔진은 부르지 않는다.
/// </summary>
public sealed class RpcSidListRoundTripTests
{
    // Scenario: RPC-007/S-15 Windows 조건으로 옮긴 sid 목록을 거꾸로 읽으면 같은 목록이 나온다
    [Theory]
    [Trait("Scenario", "RPC-007/S-15")]
    [InlineData("S-1-5-32-544")]
    [InlineData("S-1-5-32-544,S-1-5-18")]
    public void EncodeThenDecode_SidList_ListsTheSameSidsInOrder(string sids) => AssertRoundTrip(sids.Split(','));

    // Scenario: RPC-007/S-15 Windows 조건으로 옮긴 sid 목록을 거꾸로 읽으면 같은 목록이 나온다
    [Fact]
    [Trait("Scenario", "RPC-007/S-15")]
    public void EncodeThenDecode_EightHundredLongestSids_ListsTheSameSidsInOrder()
    {
        // Given: 하위 권한이 15개인 서로 다른 SID 800개
        var prefix = "S-1-5-21" + string.Concat(Enumerable.Repeat("-4294967295", 13));
        var sids = Enumerable.Range(1, 800).Select(number => prefix + "-" + number.ToString(CultureInfo.InvariantCulture)).ToArray();
        // When, Then
        AssertRoundTrip(sids);
    }

    // Scenario: RPC-007/S-16 우리가 만들지 않는 보안 설명자는 unknown으로 적는다
    [Theory]
    [Trait("Scenario", "RPC-007/S-16")]
    [InlineData("O:BAG:SYD:(A;;CC;;;S-1-5-18)(A;;CC;;;S-1-5-19)")]
    [InlineData("O:SYG:BAD:(A;;CC;;;S-1-5-18)(A;;CC;;;S-1-5-19)")]
    [InlineData("O:SYG:SYD:(A;;CC;;;S-1-5-18)(D;;CC;;;S-1-5-19)")]
    [InlineData("O:SYG:SYD:(A;;CC;;;S-1-5-18)(A;;CCDC;;;S-1-5-19)")]
    [InlineData("O:SYG:SYD:(A;;CC;;;S-1-5-18)(A;IO;CC;;;S-1-5-19)")]
    [InlineData("O:SYG:SYD:(A;;CC;;;S-1-5-18)(A;;CC;;;S-1-5-18)")]
    [InlineData("O:SYG:SYD:")]
    // ACE가 하나여도 플래그가 있으면 우리 것이 아니다(BR-16).
    [InlineData("O:SYG:SYD:(A;IO;CC;;;S-1-5-18)")]
    public void Decode_ForeignDescriptor_IsListedAsUnknown(string descriptor)
    {
        // Given
        var condition = new WindowsCondition(WindowsConditionField.RemoteUserToken, WindowsComparison.GrantsAccess, descriptor);
        // When
        var text = ListedText(RoundTrip(condition));
        // Then
        Assert.Equal("unknown", text);
    }

    private static void AssertRoundTrip(string[] sids)
    {
        // Given
        var sidJson = sids.Length == 1 ? "\"" + sids[0] + "\"" : "[\"" + string.Join("\",\"", sids) + "\"]";
        var plan = PlatformFilterPlanner.Create(Document(Rule("R", "block", "{\"sid\":" + sidJson + "}")), windowsAcceptsOpnum: true);
        var windows = Assert.Single(Assert.Single(plan.Decisions).Conditions);
        // When
        var text = ListedText(RoundTrip(windows));
        // Then
        Assert.Equal("sid=" + string.Join(',', sids), text);
    }

    private static WindowsCondition RoundTrip(WindowsCondition condition)
    {
        using var scope = new NativeScope();
        return ConditionDecoder.Decode(ConditionEncoder.Encode(condition, scope));
    }

    /// <summary>되읽은 조건 하나를 <c>filters</c> 판정 줄 "block 1 &lt;조건&gt; | x"로 적고 조건 글자만 꺼낸다.</summary>
    private static string ListedText(WindowsCondition condition)
    {
        var filter = new EngineFilter(Guid.NewGuid(), PlatformFilterAction.Block, 1, [condition], "Purplex RPC rule: x", "rules[0]", 0);
        var line = PlatformFilterListing.Lines(new EngineSnapshot(true, true, [filter], []))[1];
        return line["block 1 ".Length..line.IndexOf(" | ", StringComparison.Ordinal)];
    }
}
