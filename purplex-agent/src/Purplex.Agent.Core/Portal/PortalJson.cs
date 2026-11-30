using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Purplex.Agent.Core.Portal;

/// <summary>포털로 보내는 JSON 글자를 만드는 한 곳. 모든 메시지가 같은 표기(기본 인코더, BR-27)를 쓰게 한다.</summary>
internal static class PortalJson
{
    /// <summary>호출한 쪽이 객체 하나(시작부터 끝까지)를 쓴다. 기본 인코더가 ASCII가 아닌 글자와 &lt;&gt;&amp;'+`를 \uXXXX로 적는다.</summary>
    public static string Write(Action<Utf8JsonWriter> writeObject)
    {
        var buffer = new ArrayBufferWriter<byte>();
        var options = new JsonWriterOptions { Encoder = JavaScriptEncoder.Default };
        using (var writer = new Utf8JsonWriter(buffer, options))
        {
            writeObject(writer);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>{"success":..,"message":".."} 객체를 "header" 이름으로 쓴다.</summary>
    public static void WriteHeader(Utf8JsonWriter writer, bool success, string message)
    {
        writer.WriteStartObject("header");
        writer.WriteBoolean("success", success);
        writer.WriteString("message", message);
        writer.WriteEndObject();
    }
}
