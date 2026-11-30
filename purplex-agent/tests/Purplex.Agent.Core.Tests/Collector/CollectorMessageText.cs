using System.Globalization;
using Purplex.Agent.Core.Collector;

namespace Purplex.Agent.Core.Tests.Collector;

/// <summary>Core가 만든 보낼 값(<see cref="CollectorMessage"/>)을 예시 표의 표기로 바꾼다. 형식은 field-numbers.tsv에서 읽는다.</summary>
internal static class CollectorMessageText
{
    public static Func<int, string> Renderer(CollectorMessage message, string protoMessage)
    {
        var rows = CollectorSamples.FieldsOf(protoMessage).ToDictionary(row => row.Number);
        return number => Render(message, rows[number]);
    }

    public static string Render(CollectorMessage message, CollectorFieldRow row)
    {
        if (row.Repeated)
        {
            return string.Join('|', message.List(row.Number));
        }

        return row.Type switch
        {
            "string" => message.Text(row.Number),
            "int32" => message.Number(row.Number).ToString(CultureInfo.InvariantCulture),
            "google.protobuf.Timestamp" => message.Time(row.Number) is { } time
                ? $"{time.Seconds.ToString(CultureInfo.InvariantCulture)}/{time.Nanos.ToString(CultureInfo.InvariantCulture)}"
                : string.Empty,
            _ => throw new InvalidOperationException($"알 수 없는 형식: {row.Type}"),
        };
    }

    /// <summary>메시지의 모든 필드를 표기 글자로 모은다(어느 필드에도 없는 값을 찾을 때).</summary>
    public static IReadOnlyList<string> AllValues(CollectorMessage message, string protoMessage) =>
        [.. CollectorSamples.FieldsOf(protoMessage).Select(row => Render(message, row))];
}
