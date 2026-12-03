using System.Text.Json;

namespace Purplex.Agent.Core.InstallSetup;

/// <summary>appsettings.override.json 내용을 만든다(BR-18). 주지 않은 속성의 키는 뺀다.</summary>
public static class SetupOverrideFile
{
    public const string FileName = "appsettings.override.json";

    /// <summary>BOM 없는 UTF-8 바이트다. Utf8JsonWriter는 BOM을 쓰지 않는다.</summary>
    public static byte[] Render(SetupOptions options)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("Agent");
            WriteText(writer, "ServerPortalUrl", options.ServerPortalUrl);
            WriteText(writer, "ProtectionMode", options.ProtectionMode);
            WriteText(writer, "AgentId", options.AgentId);
            WriteSwitch(writer, "PortalTls", options.UseTls);
            WriteSwitch(writer, "GrpcTls", options.GrpcTls);
            writer.WriteString("GrpcTlsCertPath", Path.Combine(options.CertificateDirectory, "client.crt"));
            writer.WriteString("GrpcTlsKeyPath", Path.Combine(options.CertificateDirectory, "client.key"));
            writer.WriteString("GrpcTlsCaCertPath", Path.Combine(options.CertificateDirectory, "collector-ca.crt"));
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static void WriteText(Utf8JsonWriter writer, string key, string? value)
    {
        if (value is not null)
        {
            writer.WriteString(key, value);
        }
    }

    private static void WriteSwitch(Utf8JsonWriter writer, string key, bool? value)
    {
        if (value is { } flag)
        {
            writer.WriteBoolean(key, flag);
        }
    }
}
