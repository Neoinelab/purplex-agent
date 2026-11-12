using System.Diagnostics;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Infrastructure.PlatformFilters;
using Xunit.Abstractions;

namespace Purplex.Agent.Integration.Tests.PlatformFilters;

/// <summary>실제 Windows에서 opnum 판별, 되읽기, 감사 정책 읽기를 확인한다(RPC-005 BR-17, BR-36, BR-44). 동적 세션만 쓴다.</summary>
public sealed class PlatformFilterReadIntegrationTests
{
    private readonly ITestOutputHelper _output;

    public PlatformFilterReadIntegrationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    // Scenario: RPC-005/S-44 opnum 판별은 Windows에 아무 객체도 남기지 않는다
    [Fact]
    [Trait("Scenario", "RPC-005/S-44")]
    public void ProbeOpnumSupport_LeavesNoObjectBehindAndReportsWindowsVersion()
    {
        // Given
        PlatformFilterSupport.RequireEnabled();
        using var session = WindowsFilterSession.OpenDynamic();
        var engine = session.CreateEngine(PlatformFilterSupport.NewIdentity());
        var keysBefore = session.ListAllFilterKeys();
        // When
        var probe = engine.ProbeOpnumSupport();
        // Then
        var result = probe.Value;
        Assert.True(probe.Succeeded, $"opnum 판별 실패: 단계 {probe.Failure?.Step}, 오류 0x{probe.Failure?.ErrorCode:X8}");
        Assert.NotNull(result);
        _output.WriteLine($"opnum 판별 결과: {(result.Accepted ? "받음" : "받지 않음")} / Windows가 돌려준 오류 코드 0x{result.RejectionCode:X8} / Windows {Environment.OSVersion.Version}");
        Assert.Equal(result.Accepted ? 0u : 0x80320002u, result.RejectionCode);
        Assert.Equal(keysBefore.OrderBy(key => key), session.ListAllFilterKeys().OrderBy(key => key));
    }

    // Scenario: RPC-005/S-45 적용한 필터를 되읽으면 filters 출력이 계획과 같다
    [Fact]
    [Trait("Scenario", "RPC-005/S-45")]
    public void ReadOwn_AfterApply_ListingEqualsPlanLinesWithoutUnknown()
    {
        // Given
        var uuid = PlatformFilterSupport.UnusedUuid();
        var plan = PlatformFilterSupport.Plan(
            ("c-cidr", "allow", false, "{\"uuid\":\"" + uuid + "\",\"ip\":\"10.0.0.0/24\"}"),
            ("c-v6", "block", false, "{\"uuid\":\"" + uuid + "\",\"ip\":\"2001:db8::1\"}"),
            ("c-remote", "block", true, "{\"uuid\":\"" + uuid + "\",\"protocol\":\"remote\"}"),
            ("c-sid", "block", false, "{\"uuid\":\"" + uuid + "\",\"sid\":\"S-1-5-32-544\"}"));
        using var session = WindowsFilterSession.OpenDynamic();
        var engine = session.CreateEngine(PlatformFilterSupport.NewIdentity());
        Assert.True(engine.Apply(plan).Succeeded);
        // When
        var listing = PlatformFilterListing.Lines(engine.ReadOwn().Value!);
        // Then
        Assert.Equal(PlatformFilterSupport.Lines(plan), listing.Skip(1));
        Assert.DoesNotContain(listing, line => line.Contains("unknown", StringComparison.Ordinal));
    }

    // Scenario: RPC-005/S-46 감사 정책 RPC Events를 읽을 수 있다
    [Fact]
    [Trait("Scenario", "RPC-005/S-46")]
    public void ReadRpcEvents_ReturnsBothValuesWithoutErrorAndChangesNothing()
    {
        // Given
        PlatformFilterSupport.RequireEnabled();
        var before = AuditpolOutput();
        // When
        var reading = new WindowsAuditPolicyReader().ReadRpcEvents();
        // Then
        Assert.True(reading.Succeeded, $"오류 {reading.ErrorCode:X8}");
        _output.WriteLine($"성공 감사 {reading.SuccessEnabled}, 실패 감사 {reading.FailureEnabled}");
        Assert.Equal(before, AuditpolOutput());
    }

    private static string AuditpolOutput()
    {
        using var process = Process.Start(new ProcessStartInfo("auditpol", "/get /subcategory:\"RPC Events\"")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        })!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return output;
    }
}
