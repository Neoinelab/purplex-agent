using System.Text;
using Purplex.Agent.Core.SharedMemory;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.SharedMemory;

/// <summary>문서를 쓸 때마다 머리말 +24에 보고 주기를 쓰고 +28은 건드리지 않는다(LDAP-005 BR-6, BR-7).</summary>
public sealed class ReportIntervalWriteTests
{
    private const int ReportIntervalOffset = 24;
    private const int ReservedOffset = 28;

    private static byte[] DocumentA => Encoding.UTF8.GetBytes("{\"doc\":\"A\"}");

    private static byte[] DocumentB => Encoding.UTF8.GetBytes("{\"doc\":\"B-longer\"}");

    // Scenario: LDAP-005/S-04 문서를 쓸 때마다 머리말 +24에 보고 주기를 쓰고 +28은 0으로 둔다
    [Fact]
    [Trait("Scenario", "LDAP-005/S-04")]
    public void Write_TwoDocumentsWithReportInterval10_WritesTenAtOffset24AndLeavesOffset28Zero()
    {
        var window = new FakeSharedRuleWindow();
        var writer = new SharedRuleDocumentWriter(window, window, new SharedRuleSlotSettings(1, 65536, 10));

        var first = writer.Write(DocumentA);
        var afterFirst = (window.Slice(ReportIntervalOffset, 4), window.Slice(ReservedOffset, 4));
        var second = writer.Write(DocumentB);
        var afterSecond = (window.Slice(ReportIntervalOffset, 4), window.Slice(ReservedOffset, 4));

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        byte[] ten = [0x0a, 0x00, 0x00, 0x00];
        byte[] zero = [0x00, 0x00, 0x00, 0x00];
        Assert.Equal(ten, afterFirst.Item1);
        Assert.Equal(zero, afterFirst.Item2);
        Assert.Equal(ten, afterSecond.Item1);
        Assert.Equal(zero, afterSecond.Item2);
    }

    // Scenario: LDAP-005/S-04 문서를 쓸 때마다 머리말 +24에 보고 주기를 쓰고 +28은 0으로 둔다
    [Fact]
    [Trait("Scenario", "LDAP-005/S-04")]
    public void Write_WithReportInterval10_KeepsIdentityVersionAndSlotSizeOfTheHeader()
    {
        var window = new FakeSharedRuleWindow();
        var writer = new SharedRuleDocumentWriter(window, window, new SharedRuleSlotSettings(1, 65536, 10));

        writer.Write(DocumentA);

        // 식별자 "PXRULMEM", 형식 버전 1, 칸 크기 1048576(0x00100000)이 그대로다.
        byte[] identity = [.. "PXRULMEM"u8, 1, 0, 0, 0, 0x00, 0x00, 0x10, 0x00];
        Assert.Equal(identity, window.Slice(0, 16));
    }
}
