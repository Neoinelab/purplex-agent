using System.Text.Json;

namespace Purplex.Agent.Core.Portal.Logs;

/// <summary>로그 메시지 payload 글자(4.2절). 키 순서는 스펙 그대로이고 응답은 header가 첫 키이다.</summary>
public static class PortalLogPayloads
{
    public static string RuntimeLines(IReadOnlyList<string> lines) => WithLines(true, string.Empty, lines);

    public static string NoLogFiles() => WithLines(true, "No log files found", []);

    public static string Appended(IReadOnlyList<string> lines) =>
        PortalJson.Write(writer =>
        {
            writer.WriteStartObject();
            WriteLines(writer, lines);
            writer.WriteEndObject();
        });

    public static string Stopped() => HeaderOnly(true, string.Empty);

    public static string FileList(IReadOnlyList<LogFileEntry> files) => Files(true, string.Empty, files);

    public static string Chunk(LogChunk chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        return PortalJson.Write(writer =>
        {
            writer.WriteStartObject();
            PortalJson.WriteHeader(writer, true, string.Empty);
            writer.WriteNumber("chunkIndex", chunk.ChunkIndex);
            writer.WriteNumber("totalChunks", chunk.TotalChunks);
            writer.WriteString("chunkData", chunk.ChunkData);
            writer.WriteEndObject();
        });
    }

    public static string DownloadFailure(string message) =>
        PortalJson.Write(writer =>
        {
            writer.WriteStartObject();
            PortalJson.WriteHeader(writer, false, message);
            writer.WriteNumber("chunkIndex", 0);
            writer.WriteNumber("totalChunks", 0);
            writer.WriteEndObject();
        });

    internal static string RuntimeFailure(string message) => WithLines(false, message, []);

    internal static string FileListFailure(string message) => Files(false, message, []);

    internal static string LevelChange(LevelChangeResult result) =>
        PortalJson.Write(writer =>
        {
            writer.WriteStartObject();
            PortalJson.WriteHeader(writer, result.Success, result.Message);
            writer.WriteString("previous", result.Previous);
            writer.WriteString("current", result.Current);
            writer.WriteEndObject();
        });

    private static string HeaderOnly(bool success, string message) =>
        PortalJson.Write(writer =>
        {
            writer.WriteStartObject();
            PortalJson.WriteHeader(writer, success, message);
            writer.WriteEndObject();
        });

    private static string WithLines(bool success, string message, IReadOnlyList<string> lines) =>
        PortalJson.Write(writer =>
        {
            writer.WriteStartObject();
            PortalJson.WriteHeader(writer, success, message);
            WriteLines(writer, lines);
            writer.WriteEndObject();
        });

    private static void WriteLines(Utf8JsonWriter writer, IReadOnlyList<string> lines)
    {
        writer.WriteStartArray("lines");
        foreach (var line in lines)
        {
            writer.WriteStringValue(line);
        }

        writer.WriteEndArray();
    }

    private static string Files(bool success, string message, IReadOnlyList<LogFileEntry> files) =>
        PortalJson.Write(writer =>
        {
            writer.WriteStartObject();
            PortalJson.WriteHeader(writer, success, message);
            writer.WriteStartArray("files");
            foreach (var file in files)
            {
                writer.WriteStartObject();
                writer.WriteString("fileName", file.Name);
                writer.WriteString("fileDate", PortalTimestamp.StartedAt(file.LastWriteTime));
                writer.WriteNumber("fileSize", file.Length);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        });
}

/// <summary>수준 바꾸기 응답(BR-10·BR-11)에 담는 값.</summary>
internal sealed record LevelChangeResult(bool Success, string Message, string Previous, string Current);
