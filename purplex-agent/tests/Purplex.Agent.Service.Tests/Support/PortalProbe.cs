using System.Text.Json;

namespace Purplex.Agent.Service.Tests.Support;

/// <summary>에이전트가 포털로 보낸 글자에서 봉투 값을 읽는 시험 도구.</summary>
public static class PortalProbe
{
    public static string Type(string json) => Root(json).GetProperty("messageType").GetString()!;

    public static JsonElement Payload(string json) => Root(json).GetProperty("payload");

    public static string PayloadText(string json, string name) => Payload(json).GetProperty(name).ToString();

    public static IEnumerable<string> OfType(IEnumerable<string> messages, string type) =>
        messages.Where(message => Type(message) == type);

    private static JsonElement Root(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
