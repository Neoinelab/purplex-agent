using System.Text;
using System.Text.Json.Nodes;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Infrastructure.PlatformFilters;

namespace Purplex.Agent.Core.Tests.PlatformFilters;

/// <summary>
/// 정규화 문서 모양 오류(BR-3)와 Windows 조건 값 왕복(BR-7, BR-44).
/// 왕복 시험은 Infrastructure의 internal 형식(<c>ConditionEncoder</c>, <c>ConditionDecoder</c>, <c>NativeScope</c>, <c>ConditionRecord</c>)을 쓰므로
/// Infrastructure가 <c>InternalsVisibleTo Purplex.Agent.Core.Tests</c>를 열어야 컴파일된다. Windows 필터 엔진은 부르지 않는다.
/// </summary>
public sealed class PlatformFilterConversionTests
{
    // Scenario: RPC-005/S-58 정규화 문서의 모양이 기대와 다르면 계획을 만들지 않고 위치를 알린다
    [Theory]
    [Trait("Scenario", "RPC-005/S-58")]
    [InlineData("rules[0].action", "\"deny\"")]
    [InlineData("rules[1].audit", "\"yes\"")]
    [InlineData("rules[2].match.opnum", "\"3\"")]
    public void Create_WrongShape_GivesNoPlanAndNamesTheLocation(string location, string valueJson)
    {
        // Given
        var bytes = B3With(location, valueJson);
        // When
        var read = CanonicalRuleReader.Read(bytes);
        var failure = Assert.Throws<InvalidDataException>(() => PlatformFilterPlanner.Create(bytes, windowsAcceptsOpnum: true));
        // Then
        Assert.False(read.Readable);
        Assert.Equal(location, read.ErrorLocation);
        Assert.Equal($"정규화 문서를 읽지 못했습니다 ({location})", failure.Message);
    }

    // Scenario: RPC-005/S-59 Windows 조건으로 옮긴 값을 거꾸로 읽으면 원래 조건이 나온다
    [Theory]
    [Trait("Scenario", "RPC-005/S-59")]
    [InlineData("uuid=df1941c5-fe89-4e79-bf10-463657acf44d")]
    [InlineData("opnum=3")]
    [InlineData("ip=10.0.70.5")]
    [InlineData("ip=10.0.0.0/24")]
    [InlineData("ip=2001:db8::1")]
    [InlineData("ip=2001:db8::/32")]
    [InlineData("protocol=ncacn_np")]
    [InlineData("protocol=remote")]
    [InlineData("sid=S-1-5-32-544")]
    public void EncodeThenDecode_Condition_GivesTheSameConditionText(string condition)
    {
        // Given
        var plan = PlatformFilterPlanner.Create(RuleWith(condition), windowsAcceptsOpnum: true);
        var windows = Assert.Single(Assert.Single(plan.Decisions).Conditions);
        // When
        var decoded = RoundTrip(windows);
        // Then
        Assert.Equal(windows, decoded);
        Assert.Equal(condition, ConditionTextOf(decoded));
    }

    private static byte[] B3With(string location, string valueJson)
    {
        var root = JsonNode.Parse(RuleFixtures.Text("appendix-b/b3.canonical.json"))!;
        var parts = location.Split('.');
        var rules = root["rules"]!.AsArray();
        var index = int.Parse(parts[0]["rules[".Length..^1], System.Globalization.CultureInfo.InvariantCulture);
        var target = parts.Length == 3 ? rules[index]!["match"]! : rules[index]!;
        target[parts[^1]] = JsonNode.Parse(valueJson);
        return new UTF8Encoding(false).GetBytes(root.ToJsonString(new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }

    private static byte[] RuleWith(string condition)
    {
        var separator = condition.IndexOf('=', StringComparison.Ordinal);
        var key = condition[..separator];
        var value = condition[(separator + 1)..];
        var json = key == "opnum" ? value : "\"" + value + "\"";
        return new UTF8Encoding(false).GetBytes(
            "{\"apiVersion\":\"purplex/v1\",\"kind\":\"RpcRuleSet\",\"metadata\":{},\"rules\":[{\"name\":\"x\",\"action\":\"block\",\"audit\":false,\"target\":\"platform\",\"match\":{\""
            + key + "\":" + json + "}}]}");
    }

    private static WindowsCondition RoundTrip(WindowsCondition condition)
    {
        using var scope = new NativeScope();
        return ConditionDecoder.Decode(ConditionEncoder.Encode(condition, scope));
    }

    /// <summary>필터 줄 "block 1 &lt;조건&gt; | x"에서 조건 글자만 꺼낸다. 되읽기 출력(PlatformFilterListing)과 같은 표기다.</summary>
    private static string ConditionTextOf(WindowsCondition condition)
    {
        var filter = new EngineFilter(Guid.NewGuid(), PlatformFilterAction.Block, 1, [condition], "Purplex RPC rule: x", "rules[0]", 0);
        var line = PlatformFilterListing.Lines(new EngineSnapshot(true, true, [filter], []))[1];
        return line["block 1 ".Length..line.IndexOf(" | ", StringComparison.Ordinal)];
    }
}
