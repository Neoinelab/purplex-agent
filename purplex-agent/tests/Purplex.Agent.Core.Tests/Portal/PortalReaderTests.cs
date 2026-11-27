using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>포털이 보낸 메시지 읽기와 프레임 조각 모으기(PORTAL-001 BR-30, BR-32, BR-33).</summary>
public sealed class PortalReaderTests
{
    private const int FragmentSize = 65536;

    // Scenario: PORTAL-001/S-32 포털 메시지의 내용은 data가 있으면 data, 없으면 객체 전체이다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-32")]
    [InlineData("""{"messageType":"health","data":{"x":1}}""", "health", """{"x":1}""")]
    [InlineData("""{"messageType":"health"}""", "health", """{"messageType":"health"}""")]
    [InlineData("""{"messageType":"health","data":null}""", "health", "null")]
    [InlineData("""{"messageType":"ldap_config_push","data":{"document":{}}}""", "ldap_config_push", """{"document":{}}""")]
    public void Read_TextFrame_PicksDataOrWholeObject(string text, string type, string content)
    {
        var result = PortalReader.Read(PortalSamples.Utf8(text), isText: true);

        Assert.NotNull(result.Message);
        Assert.Equal(type, result.Message.MessageType);
        Assert.Equal(content, result.Message.Content);
    }

    // Scenario: PORTAL-001/S-37 읽지 못하는 메시지는 원인을 남기고 무시한다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-37")]
    [InlineData(false, "\u0001\u0002", "텍스트 메시지가 아님")]
    [InlineData(true, "hello", "JSON이 아님")]
    [InlineData(true, "[1,2]", "JSON 객체가 아님")]
    [InlineData(true, """{"data":{}}""", "messageType 없음")]
    [InlineData(true, """{"type":"health"}""", "messageType 없음")]
    [InlineData(true, """{"messageType":7}""", "messageType이 문자열이 아님")]
    public void Read_Unreadable_ReturnsWarningWithCause(bool isText, string text, string cause)
    {
        var result = PortalReader.Read(PortalSamples.Utf8(text), isText);

        Assert.Null(result.Message);
        Assert.Equal($"포털 메시지를 읽지 못해 무시합니다: {cause}", result.Warning);
    }

    // Scenario: PORTAL-001/S-38 조각을 모은 메시지 크기가 10485760바이트를 넘으면 상한 초과이다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-38")]
    [InlineData(1, 10485760, PortalAssemblyState.Complete)]
    [InlineData(160, 10485760, PortalAssemblyState.Complete)]
    [InlineData(161, 10485761, PortalAssemblyState.TooLarge)]
    [InlineData(1, 10485761, PortalAssemblyState.TooLarge)]
    public void Add_Fragments_ReportsLimitAtLastFragment(int fragments, int total, PortalAssemblyState expected)
    {
        var assembler = new PortalFrameAssembler();
        var sent = 0;
        PortalAssembly last = new(PortalAssemblyState.Incomplete, null);

        for (var index = 0; index < fragments; index++)
        {
            var isLast = index == fragments - 1;
            var size = isLast ? total - sent : FragmentSize;
            sent += size;
            last = assembler.Add(new byte[size], isLast);
            if (!isLast)
            {
                Assert.Equal(PortalAssemblyState.Incomplete, last.State);
            }
        }

        Assert.Equal(expected, last.State);
        Assert.Equal(10485760, PortalFrameAssembler.MaxMessageBytes);
        if (expected == PortalAssemblyState.Complete)
        {
            Assert.Equal(total, last.Bytes!.Length);
        }
    }
}
