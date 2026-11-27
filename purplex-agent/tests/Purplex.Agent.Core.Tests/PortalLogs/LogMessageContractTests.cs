using System.Text;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Core.Tests.Portal;

namespace Purplex.Agent.Core.Tests.PortalLogs;

/// <summary>에이전트가 보내는 로그 메시지가 계약 예시 파일과 바이트까지 같고, 요청 예시를 읽는다(PORTAL-003 BR-2, BR-57).</summary>
public sealed class LogMessageContractTests
{
    private static readonly string[] SampleLines = ["2026-11-19 10:00:00.123 +09:00 [INF] line-1", "2026-11-19 10:00:01.456 +09:00 [WRN] line-2"];
    private const string ThirdLine = "2026-11-19 10:00:02.789 +09:00 [INF] line-3";

    private static string DiskReject(double used) =>
        new LogLevelHandler(new FakeLogLevelControl(AgentLogLevel.Information), new FakeLogDrive(used), 95)
            .Handle("""{"level":"DEBUG"}""").Payloads[0];

    private static (string Type, string Payload) Build(string fixture)
    {
        var files = new[]
        {
            new LogFileEntry("agent-20261119.log", new DateTimeOffset(2026, 11, 19, 1, 2, 3, TimeSpan.Zero), 2048),
            new LogFileEntry("agent-20261112.log.gz", new DateTimeOffset(2026, 11, 12, 15, 0, 0, TimeSpan.Zero), 512),
        };
        return fixture switch
        {
            "log-level-change.agent.json" => ("log_level_change", DiskAllowed()),
            "log-level-change-disk.agent.json" => ("log_level_change", DiskReject(96)),
            "log-runtime.agent.json" => ("log_runtime", PortalLogPayloads.RuntimeLines(SampleLines)),
            "log-runtime-empty.agent.json" => ("log_runtime", PortalLogPayloads.NoLogFiles()),
            "log-runtime-appended.agent.json" => ("log_runtime_appended", PortalLogPayloads.Appended([ThirdLine])),
            "log-runtime-stop.agent.json" => ("log_runtime_stop", PortalLogPayloads.Stopped()),
            "log-file-list.agent.json" => ("log_file_list", PortalLogPayloads.FileList(files)),
            "log-file-download-chunk.agent.json" => ("log_file_download", PortalLogPayloads.Chunk(LogChunks.Split(Encoding.UTF8.GetBytes("line-1\n"))[0])),
            _ => ("log_file_download", PortalLogPayloads.DownloadFailure("Invalid path: ../appsettings.json")),
        };
    }

    private static string DiskAllowed() =>
        new LogLevelHandler(new FakeLogLevelControl(AgentLogLevel.Information), new FakeLogDrive(50), 95)
            .Handle("""{"level":"DEBUG"}""").Payloads[0];

    // Scenario: PORTAL-003/S-43 에이전트가 만든 로그 메시지는 예시 파일과 바이트까지 같다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-43")]
    [InlineData("log-level-change.agent.json")]
    [InlineData("log-level-change-disk.agent.json")]
    [InlineData("log-runtime.agent.json")]
    [InlineData("log-runtime-empty.agent.json")]
    [InlineData("log-runtime-appended.agent.json")]
    [InlineData("log-runtime-stop.agent.json")]
    [InlineData("log-file-list.agent.json")]
    [InlineData("log-file-download-chunk.agent.json")]
    [InlineData("log-file-download-error.agent.json")]
    public void Response_BuiltMessage_EqualsFixtureBytes(string fixture)
    {
        var (type, payload) = Build(fixture);

        var text = PortalMessages.Response(PortalSamples.Identity, type, payload);

        Assert.Equal(PortalSamples.Utf8(PortalSamples.Fixture(fixture)), PortalSamples.Utf8(text));
    }

    private static string Respond(string messageType, string content)
    {
        var folder = new FakeLogFolder();
        folder.Put("agent-20261119.log", "line-1\n");
        var pattern = LogFileNamePattern.From(@"C:\logs\agent-.log");
        return messageType switch
        {
            "log_level_change" => new LogLevelHandler(new FakeLogLevelControl(AgentLogLevel.Information), new FakeLogDrive(50), 95).Handle(content).Payloads[0],
            "log_runtime" => new LogRuntimeHandler(folder).Handle(content).Reply.Payloads[0],
            "log_runtime_stop" => PortalLogPayloads.Stopped(),
            "log_file_list" => new LogFileListHandler(folder).Handle().Payloads[0],
            _ => new LogFileDownloadHandler(folder, pattern).Handle(content).Payloads[0],
        };
    }

    // Scenario: PORTAL-003/S-44 포털 요청 예시를 읽고 같은 messageType으로 header부터 응답한다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-44")]
    [InlineData("log-level-change.portal.json", "log_level_change")]
    [InlineData("log-runtime.portal.json", "log_runtime")]
    [InlineData("log-runtime-stop.portal.json", "log_runtime_stop")]
    [InlineData("log-file-list.portal.json", "log_file_list")]
    [InlineData("log-file-download.portal.json", "log_file_download")]
    public void Respond_PortalRequestFixture_AnswersWithSameTypeAndHeaderFirst(string requestFile, string messageType)
    {
        var request = PortalReader.Read(PortalSamples.Utf8(PortalSamples.Fixture(requestFile)), true).Message!;

        var text = PortalMessages.Response(PortalSamples.Identity, request.MessageType, Respond(request.MessageType, request.Content));

        var parsed = LogSamples.Parse(text);
        Assert.Equal(messageType, parsed.GetProperty("messageType").GetString());
        Assert.Equal("header", LogSamples.Keys(parsed.GetProperty("payload"))[0]);
    }
}
