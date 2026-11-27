using System.Globalization;

namespace Purplex.Agent.Core.Portal;

/// <summary>startedAt 글자(BR-43). register·heartbeat·health가 같은 값을 쓰도록 한 곳에서 만든다.</summary>
public static class PortalTimestamp
{
    public static string StartedAt(DateTimeOffset startedAt) =>
        startedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
